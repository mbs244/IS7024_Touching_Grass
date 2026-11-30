using Microsoft.AspNetCore.Http.HttpResults;
using Touching_Grass.Models;
using Touching_Grass.Repositories;

namespace Touching_Grass.Endpoints;

public static class PlantEndpoints
{
    public static IEndpointRouteBuilder MapPlantEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/plants", async Task<Ok<PlantResponse[]>> (
            string? search,
            IPlantRepository repository,
            CancellationToken cancellationToken) =>
        {
            var plants = search is null
                ? await repository.GetAllAsync(cancellationToken)
                : await repository.SearchAsync(search, cancellationToken);
            var response = plants
                .Take(50)
                .Select(plant => new PlantResponse(
                    plant.Id,
                    plant.CommonName,
                    plant.ScientificName,
                    plant.WaterFactor))
                .ToArray();

            return TypedResults.Ok(response);
        })
            .AllowAnonymous()
            .WithName("GetPlants")
            .WithSummary("Get plants")
            .WithDescription("Returns up to 50 plants, optionally filtered by common or scientific name.")
            .Produces<PlantResponse[]>(StatusCodes.Status200OK);

        return endpoints;
    }
}

/// <summary>Represents a plant returned by the public plants API.</summary>
public sealed record PlantResponse(
    int Id,
    string CommonName,
    string ScientificName,
    decimal WaterFactor);
