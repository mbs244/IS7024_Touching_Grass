namespace Touching_Grass.Services;

public sealed class MushroomFeedUnavailableException : Exception
{
    public MushroomFeedUnavailableException()
        : base("The Mushroom Finder feed is unavailable.")
    {
    }
}
