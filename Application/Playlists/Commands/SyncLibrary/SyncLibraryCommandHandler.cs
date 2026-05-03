using Application.Common.Abstractions;
using Application.Playlists.Commands.DownloadPlaylist;
using Application.Playlists.Commands.RemoveLocalTracks;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.SyncLibrary;

internal sealed class SyncLibraryCommandHandler : IRequestHandler<SyncLibraryCommand, Result>
{
    private readonly IPlaylistConfigRepository _configRepository;
    private readonly IMediator _mediator;

    public SyncLibraryCommandHandler(
        IPlaylistConfigRepository configRepository,
        IMediator mediator)
    {
        _configRepository = configRepository;
        _mediator = mediator;
    }

    public async Task<Result> Handle(SyncLibraryCommand request, CancellationToken cancellationToken)
    {
        var configResult = await _configRepository.GetAllAsync(cancellationToken);
        if (configResult.IsFailure)
            return Result.Failure(configResult.Error);

        var config = configResult.Value;
        var errors = new List<Error>();

        foreach (var playlistName in request.PlaylistNames)
        {
            var entries = config
                .Where(e => string.Equals(e.Name, playlistName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (entries.Count == 0)
            {
                errors.Add(new Error("Sync.PlaylistNotConfigured",
                    $"No saved URL found for playlist '{playlistName}'. Run 'Save Playlists' first."));
                continue;
            }

            var playlistDir = Path.Combine(request.BaseDirectory, playlistName);

            foreach (var entry in entries)
            {
                var downloadResult = await _mediator.Send(
                    new DownloadPlaylistCommand(entry.Url, playlistDir), cancellationToken);

                if (downloadResult.IsFailure)
                    errors.AddRange(downloadResult.Errors.Count > 0
                        ? downloadResult.Errors
                        : [downloadResult.Error]);

                var removeResult = await _mediator.Send(
                    new RemoveLocalTracksCommand(entry.Url, playlistDir), cancellationToken);

                if (removeResult.IsFailure)
                    errors.AddRange(removeResult.Errors.Count > 0
                        ? removeResult.Errors
                        : [removeResult.Error]);
            }
        }

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
