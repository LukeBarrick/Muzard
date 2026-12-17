using Domain.Common.Abstractions;

namespace Domain.Abstractions;

public static class ArtworkErrors
{
    public static readonly Error NotAvailable = new("Artwork.NotAvailable", "The platform did not provide artwork for this track.");
    public static readonly Error Unauthorized = new("Artwork.Unauthorized", "The platform rejected the request for track artwork. Re-authenticate and try again.");
    public static readonly Error TrackNotFound = new("Artwork.TrackNotFound", "The track could not be found on the platform.");
    public const string RateLimitedCode = "Artwork.RateLimited";

    public static Error RateLimited(TimeSpan? retryAfter) => new(RateLimitedCode,
        retryAfter is { } wait
            ? $"The platform rate limited artwork requests. Try again in about {Math.Ceiling(wait.TotalMinutes)} minute(s)."
            : "The platform rate limited artwork requests. Try again later.");

    public static Error FileNotFound(string path) => new("Artwork.FileNotFound", $"The audio file '{path}' does not exist.");
    public static Error FetchFailed(string detail) => new("Artwork.FetchFailed", $"Failed to retrieve artwork. {detail}");
    public static Error ReadTagsFailed(string path, string detail) => new("Artwork.ReadTagsFailed", $"Failed to read tags from '{path}'. {detail}");
    public static Error EmbedFailed(string path, string detail) => new("Artwork.EmbedFailed", $"Failed to embed artwork into '{path}'. {detail}");
}
