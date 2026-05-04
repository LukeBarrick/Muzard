using Domain.Common.Abstractions;
using Domain.Entities;
using Domain.ValueObjects;

namespace Domain.Services;

public interface ITrackDownloadService
{
    string SupportedPlatform { get; }
    Task<Result> DownloadAsync(Track track, DownloadPath path, CancellationToken cancellationToken = default);
}
