using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;

namespace Infrastructure.Common;

/// <summary>
/// Selects the correct <see cref="IPlaylistFetchStrategy"/> at runtime.
/// All registered strategies are injected as <see cref="IEnumerable{IPlaylistFetchStrategy}"/>;
/// selection is via <see cref="IPlaylistFetchStrategy.CanHandle"/> or an O(1) dictionary
/// lookup by <see cref="IPlaylistFetchStrategy.PlatformName"/>.
/// No type-checking IF conditions are used.
/// </summary>
internal sealed class PlaylistStrategyResolver : IPlaylistStrategyResolver
{
    private readonly IReadOnlyList<IPlaylistFetchStrategy> _strategies;
    private readonly Dictionary<string, IPlaylistFetchStrategy> _byPlatform;

    public PlaylistStrategyResolver(IEnumerable<IPlaylistFetchStrategy> strategies)
    {
        _strategies = strategies.ToList();
        _byPlatform = _strategies.ToDictionary(
            s => s.PlatformName,
            s => s,
            StringComparer.OrdinalIgnoreCase);
    }

    public Result<IPlaylistFetchStrategy> ResolveByUrl(string rawUrl)
    {
        foreach (var strategy in _strategies)
        {
            if (strategy.CanHandle(rawUrl))
                return Result.Success(strategy);
        }

        return Result.Failure<IPlaylistFetchStrategy>(
            new Error("Strategy.UnknownUrl",
                $"No playlist strategy can handle the URL '{rawUrl}'. Ensure it is a valid Spotify or SoundCloud playlist URL."));
    }

    public Result<IPlaylistFetchStrategy> ResolveByPlatform(string platformName)
    {
        if (_byPlatform.TryGetValue(platformName, out var strategy))
            return Result.Success(strategy);

        return Result.Failure<IPlaylistFetchStrategy>(
            new Error("Strategy.UnknownPlatform",
                $"No playlist strategy is registered for platform '{platformName}'."));
    }
}
