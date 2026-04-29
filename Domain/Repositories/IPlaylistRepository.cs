using Domain.Common.Abstractions;
using Domain.Entities;
using Domain.ValueObjects;

namespace Domain.Repositories;

public interface IPlaylistRepository
{
    Task<Result<Playlist>> GetByUrlAsync(SpotifyPlaylistUrl url, CancellationToken cancellationToken = default);
    Task<Result<IReadOnlyList<Playlist>>> GetUserPlaylistsAsync(CancellationToken cancellationToken = default);
}
