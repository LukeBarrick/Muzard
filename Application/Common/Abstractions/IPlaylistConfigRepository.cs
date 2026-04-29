using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

public interface IPlaylistConfigRepository
{
    Task<Result<Dictionary<string, string>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(Dictionary<string, string> nameToUrl, CancellationToken cancellationToken = default);
}
