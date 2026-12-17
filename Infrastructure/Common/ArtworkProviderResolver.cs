using Application.Common.Abstractions;
using Domain.Common.Abstractions;

namespace Infrastructure.Common;

internal sealed class ArtworkProviderResolver : IArtworkProviderResolver
{
    private readonly Dictionary<string, IArtworkProvider> _byPlatform;

    public ArtworkProviderResolver(IEnumerable<IArtworkProvider> providers)
    {
        _byPlatform = providers.ToDictionary(
            p => p.PlatformName,
            p => p,
            StringComparer.OrdinalIgnoreCase);
    }

    public Result<IArtworkProvider> ResolveByPlatform(string platformName)
    {
        if (_byPlatform.TryGetValue(platformName, out var provider))
            return Result.Success(provider);

        return Result.Failure<IArtworkProvider>(
            new Error("Artwork.UnknownPlatform",
                $"No artwork provider is registered for platform '{platformName}'."));
    }
}
