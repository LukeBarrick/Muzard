using Application.Common.Abstractions;
using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Repositories;
using Domain.Services;
using Domain.ValueObjects;
using MediatR;

namespace Application.Playlists.Commands.DownloadPlaylist;

internal sealed class DownloadPlaylistCommandHandler : IRequestHandler<DownloadPlaylistCommand, Result>
{
    private readonly IPlaylistRepository _playlistRepository;
    private readonly ITrackDownloadService _trackDownloadService;
    private readonly IProgressReporter _progressReporter;

    public DownloadPlaylistCommandHandler(
        IPlaylistRepository playlistRepository,
        ITrackDownloadService trackDownloadService,
        IProgressReporter progressReporter)
    {
        _playlistRepository = playlistRepository;
        _trackDownloadService = trackDownloadService;
        _progressReporter = progressReporter;
    }

    public async Task<Result> Handle(DownloadPlaylistCommand request, CancellationToken cancellationToken)
    {
        var urlResult = SpotifyPlaylistUrl.Create(request.PlaylistUrl);
        if (urlResult.IsFailure)
            return Result.Failure(urlResult.Error);

        var pathResult = DownloadPath.Create(request.OutputFolder);
        if (pathResult.IsFailure)
            return Result.Failure(pathResult.Error);

        var playlistResult = await _playlistRepository.GetByUrlAsync(urlResult.Value, cancellationToken);
        if (playlistResult.IsFailure)
            return Result.Failure(playlistResult.Error);

        var playlist = playlistResult.Value;
        var errors = new List<Error>();

        _progressReporter.ReportPlaylistStart(playlist.Name, playlist.Tracks.Count);

        int index = 0;
        foreach (var track in playlist.Tracks)
        {
            index++;

            var downloadResult = await _trackDownloadService.DownloadAsync(track, pathResult.Value, cancellationToken);

            if (downloadResult.IsSuccess)
            {
                _progressReporter.ReportTrackResult(index, playlist.Tracks.Count, $"{track.Artist} - {track.Title}", true, null);
            }
            else
            {
                _progressReporter.ReportTrackResult(index, playlist.Tracks.Count, $"{track.Artist} - {track.Title}", false, downloadResult.Error.message);
                errors.Add(new Error(
                    $"{downloadResult.Error.code}:{track.Id}",
                    $"Track '{track.Artist} - {track.Title}': {downloadResult.Error.message}"));
            }
        }

        _progressReporter.ReportPlaylistComplete(playlist.Tracks.Count - errors.Count, errors.Count);

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
