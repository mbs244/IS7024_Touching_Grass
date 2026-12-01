using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Touching_Grass.Models;

namespace Touching_Grass.Services;

public sealed class MushroomFeedService(
    HttpClient httpClient,
    ILogger<MushroomFeedService> logger)
{
    public async Task<IReadOnlyList<MushroomFeedItem>> GetMushroomsAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync(
                string.Empty,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Mushroom Finder feed returned HTTP status {StatusCode}.",
                    response.StatusCode);
                throw new MushroomFeedUnavailableException();
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var mushrooms = await JsonSerializer.DeserializeAsync<List<MushroomFeedItem>>(
                stream,
                new JsonSerializerOptions(JsonSerializerDefaults.Web),
                cancellationToken);
            return mushrooms ?? throw new MushroomFeedUnavailableException();
        }
        catch (MushroomFeedUnavailableException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Mushroom Finder feed request timed out.");
            throw new MushroomFeedUnavailableException();
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Mushroom Finder feed request failed.");
            throw new MushroomFeedUnavailableException();
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Mushroom Finder feed returned invalid JSON.");
            throw new MushroomFeedUnavailableException();
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Mushroom Finder feed response could not be read.");
            throw new MushroomFeedUnavailableException();
        }
    }
}
