using Domain.Common.Abstractions;
using Domain.Entities;

namespace Application.Common.Abstractions;

/// <summary>
/// Platform-specific strategy for fetching playlists.
/// Registered as <see cref="IEnumerable{IPlaylistFetchStrategy}"/> in DI;
/// <see cref="IPlaylistStrategyResolver"/> selects the correct instance at runtime.
/// </summary>
public interface IPlaylistFetchStrategy
{
    /// <summary>Human-readable platform identifier, e.g. "Spotify" or "SoundCloud".</summary>
    string PlatformName { get; }

    /// <summary>Returns true if this strategy can handle the given raw URL/URN.</summary>
    bool CanHandle(string rawUrl);

    /// <summary>Fetch a single playlist by its raw URL or URN.</summary>
    Task<Result<Playlist>> GetByUrlAsync(string rawUrl, CancellationToken cancellationToken = default);

    /// <summary>Fetch all playlists owned by the authenticated user.</summary>
    Task<Result<IReadOnlyList<Playlist>>> GetUserPlaylistsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Build the stable URL/URN that should be stored in <c>playlists.json</c>
    /// given a playlist's <see cref="Domain.Entities.Playlist.Id"/>.
    /// </summary>
    string BuildConfigUrl(string playlistId);
}
