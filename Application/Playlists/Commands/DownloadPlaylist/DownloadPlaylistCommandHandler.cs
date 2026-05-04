using Application.Common.Abstractions;
using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.ValueObjects;
using MediatR;

namespace Application.Playlists.Commands.DownloadPlaylist;

internal sealed class DownloadPlaylistCommandHandler : IRequestHandler<DownloadPlaylistCommand, Result>
{
    private readonly IPlaylistStrategyResolver _strategyResolver;
    private readonly ITrackDownloadServiceResolver _downloadServiceResolver;
    private readonly IProgressReporter _progressReporter;

    public DownloadPlaylistCommandHandler(
        IPlaylistStrategyResolver strategyResolver,
        ITrackDownloadServiceResolver downloadServiceResolver,
        IProgressReporter progressReporter)
    {
        _strategyResolver = strategyResolver;
        _downloadServiceResolver = downloadServiceResolver;
        _progressReporter = progressReporter;
    }

    public async Task<Result> Handle(DownloadPlaylistCommand request, CancellationToken cancellationToken)
    {
        var strategyResult = _strategyResolver.ResolveByUrl(request.PlaylistUrl);
        if (strategyResult.IsFailure)
            return Result.Failure(strategyResult.Error);

        var downloadServiceResult = _downloadServiceResolver.ResolveByPlatform(strategyResult.Value.PlatformName);
        if (downloadServiceResult.IsFailure)
            return Result.Failure(downloadServiceResult.Error);

        var pathResult = DownloadPath.Create(request.OutputFolder);
        if (pathResult.IsFailure)
            return Result.Failure(pathResult.Error);

        var playlistResult = await strategyResult.Value.GetByUrlAsync(request.PlaylistUrl, cancellationToken);
        if (playlistResult.IsFailure)
            return Result.Failure(playlistResult.Error);

        var playlist = playlistResult.Value;
        var errors = new List<Error>();

        _progressReporter.ReportPlaylistStart(playlist.Name, playlist.Tracks.Count);

        int index = 0;
        foreach (var track in playlist.Tracks)
        {
            index++;

            var downloadResult = await downloadServiceResult.Value.DownloadAsync(track, pathResult.Value, cancellationToken);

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
