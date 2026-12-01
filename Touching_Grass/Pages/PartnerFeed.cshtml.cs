using Microsoft.AspNetCore.Mvc.RazorPages;
using Touching_Grass.Models;
using Touching_Grass.Services;

namespace Touching_Grass.Pages;

public sealed class PartnerFeedModel(MushroomFeedService mushroomFeedService) : PageModel
{
    public IReadOnlyList<MushroomFeedItem> Mushrooms { get; private set; } = [];

    public bool IsUnavailable { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Mushrooms = await mushroomFeedService.GetMushroomsAsync(cancellationToken);
        }
        catch (MushroomFeedUnavailableException)
        {
            IsUnavailable = true;
        }
    }

    public static string DisplayValue(string? value) =>
        string.IsNullOrWhiteSpace(value) || string.Equals(value.Trim(), "NA", StringComparison.OrdinalIgnoreCase)
            ? "Unknown"
            : value;
}
