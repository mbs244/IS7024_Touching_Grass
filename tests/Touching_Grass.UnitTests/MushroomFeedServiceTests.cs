using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Touching_Grass.Services;

namespace Touching_Grass.UnitTests;

public sealed class MushroomFeedServiceTests
{
    [Fact]
    public async Task GetMushroomsDeserializesFeedAndSendsConfiguredRequest()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = new HttpClient(new FakeHttpMessageHandler(request =>
        {
            capturedRequest = request;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """[{"commonName":"Fly Agaric","scientificName":"Amanita muscaria","edibility":"poisonous","regions":"Midwest, Northeast, Pacific Northwest, West Coast","states":"Ohio, Oregon","seasons":"Spring, Fall, Winter","habitat":"woods","imageUrl":"/images/mushrooms/amanita-muscaria.jpg"}]""")
            };
        }))
        {
            BaseAddress = new Uri("https://mushroom-feed.test/api/mushrooms")
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PlantWise/1.0");

        var mushrooms = await new MushroomFeedService(
            client,
            NullLogger<MushroomFeedService>.Instance).GetMushroomsAsync();

        var mushroom = Assert.Single(mushrooms);
        Assert.Equal("Fly Agaric", mushroom.CommonName);
        Assert.Equal("Amanita muscaria", mushroom.ScientificName);
        Assert.Equal("poisonous", mushroom.Edibility);
        Assert.Equal("Midwest, Northeast, Pacific Northwest, West Coast", mushroom.Regions);
        Assert.Equal("Ohio, Oregon", mushroom.States);
        Assert.Equal("Spring, Fall, Winter", mushroom.Seasons);
        Assert.Equal("woods", mushroom.Habitat);
        Assert.NotNull(capturedRequest);
        Assert.Equal("https://mushroom-feed.test/api/mushrooms", capturedRequest!.RequestUri!.AbsoluteUri);
        Assert.Contains(capturedRequest.Headers.UserAgent, header => header.Product?.Name == "PlantWise");
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"error":"unavailable"}""")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public async Task GetMushroomsReturnsSanitizedFailureForUnavailableOrInvalidFeed(
        HttpStatusCode statusCode,
        string content)
    {
        using var client = new HttpClient(new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(content)
            }))
        {
            BaseAddress = new Uri("https://mushroom-feed.test/api/mushrooms")
        };

        var exception = await Assert.ThrowsAsync<MushroomFeedUnavailableException>(() =>
            new MushroomFeedService(client, NullLogger<MushroomFeedService>.Instance)
                .GetMushroomsAsync());

        Assert.Equal("The Mushroom Finder feed is unavailable.", exception.Message);
        Assert.DoesNotContain(content, exception.Message);
        Assert.Null(exception.InnerException);
    }
}
