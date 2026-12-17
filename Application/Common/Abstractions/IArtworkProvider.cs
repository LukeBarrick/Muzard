using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

/// <summary>Raw cover image bytes together with their MIME type (e.g. <c>image/jpeg</c>).</summary>
public sealed record ArtworkImage(byte[] Data, string MimeType);

/// <summary>
/// Platform-specific strategy for retrieving a track's cover art.
/// Registered as <see cref="IEnumerable{IArtworkProvider}"/> in DI;
/// <see cref="IArtworkProviderResolver"/> selects the correct instance by <see cref="PlatformName"/>.
/// </summary>
public interface IArtworkProvider
{
    /// <summary>Human-readable platform identifier, e.g. "Spotify" or "SoundCloud".</summary>
    string PlatformName { get; }

    /// <summary>Fetch artwork for a Spotify track id or SoundCloud track URN.</summary>
    Task<Result<ArtworkImage>> GetArtworkAsync(string trackId, CancellationToken cancellationToken = default);
}
