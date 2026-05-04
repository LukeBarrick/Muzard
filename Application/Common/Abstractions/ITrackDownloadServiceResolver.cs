using Domain.Common.Abstractions;
using Domain.Services;

namespace Application.Common.Abstractions;

public interface ITrackDownloadServiceResolver
{
    Result<ITrackDownloadService> ResolveByPlatform(string platformName);
}
