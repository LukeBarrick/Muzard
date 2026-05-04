using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Services;

namespace Infrastructure.Common;

internal sealed class TrackDownloadServiceResolver : ITrackDownloadServiceResolver
{
    private readonly Dictionary<string, ITrackDownloadService> _byPlatform;

    public TrackDownloadServiceResolver(IEnumerable<ITrackDownloadService> services)
    {
        _byPlatform = services.ToDictionary(
            s => s.SupportedPlatform,
            s => s,
            StringComparer.OrdinalIgnoreCase);
    }

    public Result<ITrackDownloadService> ResolveByPlatform(string platformName)
    {
        if (_byPlatform.TryGetValue(platformName, out var service))
            return Result.Success(service);

        return Result.Failure<ITrackDownloadService>(
            new Error("DownloadService.UnknownPlatform",
                $"No track download service is registered for platform '{platformName}'."));
    }
}
