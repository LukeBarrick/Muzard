using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

public interface IArtworkProviderResolver
{
    Result<IArtworkProvider> ResolveByPlatform(string platformName);
}
