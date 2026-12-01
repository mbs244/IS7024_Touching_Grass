using Touching_Grass.Models;
using Touching_Grass.Pages;
using Touching_Grass.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Touching_Grass.UnitTests;

public sealed class PartnerFeedPageTests : IClassFixture<RazorPagesTestHost>
{
    private readonly RazorPagesTestHost _host;

    public PartnerFeedPageTests(RazorPagesTestHost host)
    {
        _host = host;
    }

    [Fact]
    public async Task PartnerFeedRendersExpectedColumnsUnknownValuesAndSafetyNotice()
    {
        var response = await _host.Client.GetAsync("/PartnerFeed");
        var content = await response.Content.ReadAsStringAsync();

        response.EnsureSuccessStatusCode();
        Assert.Contains("Mushroom Finder", content);
        Assert.Contains("Common name", content);
        Assert.Contains("Scientific name", content);
        Assert.Contains("Edibility", content);
        Assert.Contains("Regions", content);
        Assert.Contains("Seasons", content);
        Assert.Contains("Habitat", content);
        Assert.Contains("Fly Agaric", content);
        Assert.Contains("Amanita muscaria", content);
        Assert.Contains("Midwest, Northeast", content);
        Assert.Contains("Spring, Fall", content);
        Assert.Contains("Unknown", content);
        Assert.Contains(
            "Data comes from the Mushroom Finder app and is for identification only, not eating advice.",
            content);
        Assert.DoesNotContain("/images/mushrooms/amanita-muscaria.jpg", content);
        Assert.DoesNotContain("Photo by Example", content);
        Assert.Contains("href=\"/PartnerFeed\"", content);
    }

    [Fact]
    public async Task PartnerFeedPageShowsUnavailableStateWhenFeedFails()
    {
        using var client = new HttpClient(new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable)))
        {
            BaseAddress = new Uri("https://mushroom-feed.test/api/mushrooms")
        };
        var page = new PartnerFeedModel(
            new MushroomFeedService(client, NullLogger<MushroomFeedService>.Instance));

        await page.OnGetAsync(CancellationToken.None);

        Assert.True(page.IsUnavailable);
        Assert.Empty(page.Mushrooms);
    }

    [Theory]
    [InlineData(null, "Unknown")]
    [InlineData("", "Unknown")]
    [InlineData("NA", "Unknown")]
    [InlineData("nA", "Unknown")]
    [InlineData("Fly Agaric", "Fly Agaric")]
    public void DisplayValueMapsMissingAndNaValues(string? value, string expected) =>
        Assert.Equal(expected, PartnerFeedModel.DisplayValue(value));

    [Fact]
    public void DisplayValuePreservesCommaSeparatedStringsAndMapsNa()
    {
        Assert.Equal("Midwest, Northeast, Pacific Northwest, West Coast",
            PartnerFeedModel.DisplayValue("Midwest, Northeast, Pacific Northwest, West Coast"));
        Assert.Equal("Spring, Fall, Winter", PartnerFeedModel.DisplayValue("Spring, Fall, Winter"));
        Assert.Equal(" Midwest, Northeast ", PartnerFeedModel.DisplayValue(" Midwest, Northeast "));
        Assert.Equal("Unknown", PartnerFeedModel.DisplayValue("NA"));
    }
}
