using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

/// <summary>
/// Selects the correct <see cref="IPlaylistFetchStrategy"/> at runtime.
/// </summary>
public interface IPlaylistStrategyResolver
{
    /// <summary>
    /// Returns the first registered strategy whose <see cref="IPlaylistFetchStrategy.CanHandle"/>
    /// returns <see langword="true"/> for <paramref name="rawUrl"/>.
    /// </summary>
    Result<IPlaylistFetchStrategy> ResolveByUrl(string rawUrl);

    /// <summary>
    /// Returns the strategy registered for the given <paramref name="platformName"/>
    /// (case-insensitive, e.g. "Spotify" or "SoundCloud").
    /// </summary>
    Result<IPlaylistFetchStrategy> ResolveByPlatform(string platformName);
}
