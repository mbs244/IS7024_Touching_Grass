using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Touching_Grass.Models;
using Touching_Grass.Repositories;

namespace Touching_Grass.UnitTests;

public sealed class PlantApiTests
{
    [Fact]
    public async Task GetPlants_IsAnonymous_ReturnsOnlyPublicFields_AndCapsResultsAtFifty()
    {
        var repository = new StubPlantRepository(CreatePlants(55));
        using var factory = CreateFactory(repository);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/api/plants");
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var plants = payload.RootElement;
        Assert.Equal(50, plants.GetArrayLength());
        Assert.Equal(1, plants[0].GetProperty("id").GetInt32());
        Assert.Equal("Maple 1", plants[0].GetProperty("commonName").GetString());
        Assert.Equal("Scientificus plantus 1", plants[0].GetProperty("scientificName").GetString());
        Assert.Equal(0.4m, plants[0].GetProperty("waterFactor").GetDecimal());
        Assert.Equal(
            ["id", "commonName", "scientificName", "waterFactor"],
            plants[0].EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(1, repository.GetAllCallCount);
        Assert.Null(repository.LastSearchTerm);
    }

    [Fact]
    public async Task GetPlants_WithSearch_UsesSearchAsync_AndCapsResultsAtFifty()
    {
        var repository = new StubPlantRepository(CreatePlants(55));
        using var factory = CreateFactory(repository);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/plants?search=maple");
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(50, payload.RootElement.GetArrayLength());
        Assert.Equal("maple", repository.LastSearchTerm);
        Assert.Equal(0, repository.GetAllCallCount);
    }

    private static WebApplicationFactory<Program> CreateFactory(IPlantRepository repository)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Development");
            builder.UseSetting("applicationName", typeof(Program).Assembly.GetName().Name);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPlantRepository>();
                services.AddSingleton(repository);
            });
        });
    }

    private static IReadOnlyList<Plant> CreatePlants(int count) =>
        Enumerable.Range(1, count)
            .Select(id => new Plant
            {
                Id = id,
                CommonName = $"Maple {id}",
                ScientificName = $"Scientificus plantus {id}",
                WaterFactor = 0.4m
            })
            .ToArray();

    private sealed class StubPlantRepository(IReadOnlyList<Plant> plants) : IPlantRepository
    {
        public int GetAllCallCount { get; private set; }

        public string? LastSearchTerm { get; private set; }

        public Task<IReadOnlyList<Plant>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            GetAllCallCount++;
            return Task.FromResult(plants);
        }

        public Task<PlantMatch> FindAsync(string plantName, CancellationToken cancellationToken = default) =>
            Task.FromResult(PlantMatch.Missing());

        public Task<IReadOnlyList<Plant>> SearchAsync(string searchTerm, CancellationToken cancellationToken = default)
        {
            LastSearchTerm = searchTerm;
            return Task.FromResult(plants);
        }

        public Task<Plant?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Plant?>(null);
    }
}
