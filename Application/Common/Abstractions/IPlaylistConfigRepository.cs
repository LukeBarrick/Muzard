using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

public interface IPlaylistConfigRepository
{
    Task<Result<IReadOnlyList<PlaylistConfigEntry>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(IReadOnlyList<PlaylistConfigEntry> entries, CancellationToken cancellationToken = default);
}
