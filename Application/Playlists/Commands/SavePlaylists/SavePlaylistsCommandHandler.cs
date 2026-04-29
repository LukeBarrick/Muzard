using Application.Common.Abstractions;
using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Repositories;
using MediatR;

namespace Application.Playlists.Commands.SavePlaylists;

internal sealed class SavePlaylistsCommandHandler : IRequestHandler<SavePlaylistsCommand, Result>
{
    private readonly IPlaylistRepository _playlistRepository;
    private readonly IPlaylistConfigRepository _configRepository;

    public SavePlaylistsCommandHandler(
        IPlaylistRepository playlistRepository,
        IPlaylistConfigRepository configRepository)
    {
        _playlistRepository = playlistRepository;
        _configRepository = configRepository;
    }

    public async Task<Result> Handle(SavePlaylistsCommand request, CancellationToken cancellationToken)
    {
        var userPlaylistsResult = await _playlistRepository.GetUserPlaylistsAsync(cancellationToken);
        if (userPlaylistsResult.IsFailure)
            return Result.Failure(userPlaylistsResult.Error);

        var userPlaylists = userPlaylistsResult.Value;

        var existingConfigResult = await _configRepository.GetAllAsync(cancellationToken);
        if (existingConfigResult.IsFailure)
            return Result.Failure(existingConfigResult.Error);

        var config = existingConfigResult.Value;
        var errors = new List<Error>();

        foreach (var name in request.PlaylistNames)
        {
            var matched = userPlaylists.FirstOrDefault(p =>
                string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

            if (matched is null)
            {
                errors.Add(ApplicationError.PlaylistNotFoundByName(name));
                continue;
            }

            config[matched.Name] = $"https://open.spotify.com/playlist/{matched.Id}";
        }

        var saveResult = await _configRepository.SaveAsync(config, cancellationToken);
        if (saveResult.IsFailure)
            return saveResult;

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
