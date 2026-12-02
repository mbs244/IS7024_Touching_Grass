using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using Touching_Grass.Data;
using Touching_Grass.Endpoints;
using Touching_Grass.Models;
using Touching_Grass.Repositories;
using Touching_Grass.Services;

var builder = WebApplication.CreateBuilder(args);

var isDevelopment = builder.Environment.IsDevelopment();
if (isDevelopment)
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseInMemoryDatabase("Touching_Grass.Development.Identity"));
    builder.Services.AddDefaultIdentity<ApplicationUser>(ConfigureIdentity)
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();
    builder.Services.AddSingleton<LocalUserPlantService>();
    builder.Services.AddSingleton<IUserPlantService>(services =>
        services.GetRequiredService<LocalUserPlantService>());
}
else
{
    var configuredConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(configuredConnectionString))
    {
        throw new InvalidOperationException(
            "Azure persistence mode requires the protected ConnectionStrings:DefaultConnection setting.");
    }

    var connectionString = BuildManagedIdentityConnectionString(configuredConnectionString);

    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(connectionString));
    builder.Services.AddDefaultIdentity<ApplicationUser>(ConfigureIdentity)
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();
    builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();
    builder.Services.AddScoped<IUserPlantService, UserPlantService>();
}

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.SecurePolicy = isDevelopment
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
});
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AddPageRoute("/Index", "/Index");
});
builder.Services.AddAuthorization();
builder.Services.AddSingleton<JsonDataLoader>();
builder.Services.AddSingleton<IZipLookupService, ZipLookupService>();
builder.Services.AddSingleton<IPlantRepository, PlantRepository>();
builder.Services.AddHttpClient<OpenMeteoService>((services, client) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri(configuration["WeatherApis:OpenMeteo:BaseUrl"]
        ?? throw new InvalidOperationException("Open-Meteo base URL is not configured."));
    client.Timeout = TimeSpan.FromSeconds(
        configuration.GetValue<double>("WeatherApis:OpenMeteo:TimeoutSeconds"));
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PlantWise/1.0");
});
builder.Services.AddHttpClient<MushroomFeedService>((services, client) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri(configuration["MushroomFeed:Url"]
        ?? throw new InvalidOperationException("Mushroom Finder feed URL is not configured."));
    client.Timeout = TimeSpan.FromSeconds(
        configuration.GetValue<double>("MushroomFeed:TimeoutSeconds"));
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PlantWise/1.0");
});
builder.Services.AddHttpClient<VisualCrossingService>((services, client) =>
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        client.BaseAddress = new Uri(configuration["WeatherApis:VisualCrossing:BaseUrl"]
            ?? throw new InvalidOperationException("Visual Crossing base URL is not configured."));
        client.Timeout = TimeSpan.FromSeconds(
            configuration.GetValue<double>("WeatherApis:VisualCrossing:TimeoutSeconds"));
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PlantWise/1.0");
    })
    .RemoveAllLoggers();
builder.Services.AddScoped<IWateringCalculatorService, WateringCalculatorService>();
builder.Services.AddSingleton<IWaterStatusMessageService, WaterStatusMessageService>();

var app = builder.Build();

if (!isDevelopment)
{
    await ApplyPendingMigrationsAsync(app);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
app.MapPlantEndpoints();
if (!isDevelopment)
{
    app.MapHealthChecks("/health");
}

app.Run();

static async Task ApplyPendingMigrationsAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("StartupDatabaseMigration");
    var maxAttempts = Math.Max(1, configuration.GetValue<int?>("DatabaseStartup:MaxAttempts") ?? 5);
    var initialDelaySeconds = Math.Max(1, configuration.GetValue<int?>("DatabaseStartup:InitialDelaySeconds") ?? 2);
    var delay = TimeSpan.FromSeconds(initialDelaySeconds);
    Exception? lastException = null;

    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            var canConnect = await db.Database.CanConnectAsync();
            if (!canConnect)
            {
                throw new InvalidOperationException("Unable to establish database connectivity.");
            }

            await db.Database.MigrateAsync();

            logger.LogInformation(
                "Startup database migration completed successfully on attempt {Attempt}/{MaxAttempts}.",
                attempt,
                maxAttempts);
            return;
        }
        catch (Exception ex) when (attempt < maxAttempts && IsTransientDatabaseStartupException(ex))
        {
            lastException = ex;
            logger.LogWarning(
                ex,
                "Startup database migration attempt {Attempt}/{MaxAttempts} failed; retrying in {DelaySeconds} second(s).",
                attempt,
                maxAttempts,
                delay.TotalSeconds);
            await Task.Delay(delay);
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 30));
        }
        catch (Exception ex)
        {
            lastException = ex;
            break;
        }
    }

    logger.LogCritical(lastException, "Startup database migration failed; application readiness is blocked.");
    throw new InvalidOperationException("The application database is unavailable.", lastException);
}

static bool IsTransientDatabaseStartupException(Exception exception) =>
    exception is SqlException
    || exception is TimeoutException
    || exception is DbException
    || exception is InvalidOperationException;

static string BuildManagedIdentityConnectionString(string configuredConnectionString)
{
    var builder = new SqlConnectionStringBuilder(configuredConnectionString);
    if (!string.IsNullOrWhiteSpace(builder.UserID) || !string.IsNullOrWhiteSpace(builder.Password))
    {
        throw new InvalidOperationException(
            "Azure persistence mode requires passwordless managed identity authentication.");
    }

    builder.Encrypt = true;
    builder.TrustServerCertificate = false;
    builder["Authentication"] = "Active Directory Managed Identity";
    return builder.ConnectionString;
}

static void ConfigureIdentity(IdentityOptions options)
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 8;
    options.Password.RequiredUniqueChars = 1;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
}

public partial class Program;
