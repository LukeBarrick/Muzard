using Application.Common.Abstractions;
using Application.Playlists.Commands.DownloadPlaylist;
using Application.Playlists.Commands.PopulateTrackArtwork;
using Application.Playlists.Commands.RemoveLocalTracks;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.SyncLibrary;

internal sealed class SyncLibraryCommandHandler : IRequestHandler<SyncLibraryCommand, Result>
{
    private readonly IPlaylistConfigRepository _configRepository;
    private readonly IPlaylistStrategyResolver _strategyResolver;
    private readonly IMediator _mediator;

    public SyncLibraryCommandHandler(
        IPlaylistConfigRepository configRepository,
        IPlaylistStrategyResolver strategyResolver,
        IMediator mediator)
    {
        _configRepository = configRepository;
        _strategyResolver = strategyResolver;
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

                errors.AddRange(await PopulateArtworkAsync(entry.Url, playlistDir, cancellationToken));
            }
        }

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }

    private async Task<List<Error>> PopulateArtworkAsync(
        string playlistUrl, string playlistDir, CancellationToken cancellationToken)
    {
        var errors = new List<Error>();

        var strategyResult = _strategyResolver.ResolveByUrl(playlistUrl);
        if (strategyResult.IsFailure)
        {
            errors.Add(strategyResult.Error);
            return errors;
        }

        var playlistResult = await strategyResult.Value.GetByUrlAsync(playlistUrl, cancellationToken);
        if (playlistResult.IsFailure)
        {
            errors.Add(playlistResult.Error);
            return errors;
        }

        foreach (var track in playlistResult.Value.Tracks)
        {
            var filePath = Path.Combine(playlistDir, track.SafeFileName + ".mp3");
            if (!File.Exists(filePath))
                continue;

            var artworkResult = await _mediator.Send(
                new PopulateTrackArtworkCommand(strategyResult.Value.PlatformName, track.Id, filePath),
                cancellationToken);

            if (artworkResult.IsSuccess)
                continue;

            if (artworkResult.Error.Code == ArtworkErrors.RateLimitedCode)
            {
                // Further requests would only extend the platform's rate limit window
                errors.Add(artworkResult.Error);
                break;
            }

            errors.Add(new Error(
                $"{artworkResult.Error.Code}:{track.Id}",
                $"Artwork for '{track.Artist} - {track.Title}': {artworkResult.Error.Message}"));
        }

        return errors;
    }
}
