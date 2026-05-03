using Application.Common.Abstractions;
using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.RemoveLocalTracks;

internal sealed class RemoveLocalTracksCommandHandler : IRequestHandler<RemoveLocalTracksCommand, Result>
{
    private readonly IPlaylistStrategyResolver _strategyResolver;

    public RemoveLocalTracksCommandHandler(IPlaylistStrategyResolver strategyResolver)
    {
        _strategyResolver = strategyResolver;
    }

    public async Task<Result> Handle(RemoveLocalTracksCommand request, CancellationToken ct)
    {
        var strategyResult = _strategyResolver.ResolveByUrl(request.playlistUrl);
        if (strategyResult.IsFailure)
            return strategyResult;

        var playlistResult = await strategyResult.Value.GetByUrlAsync(request.playlistUrl, ct);
        if (playlistResult.IsFailure)
            return playlistResult;


        var strategyPlatformName = strategyResult.Value.PlatformName;
        var playlist = playlistResult.Value;
        var errors = new List<Error>();

        if (FileHelpers.DoesSnapshotFileExist(request.inputPath, strategyPlatformName))
        {
            var snapshotResult = FileHelpers.ReadPlaylistSnapshot(request.inputPath, strategyPlatformName);
            if (snapshotResult.IsFailure)
                return snapshotResult;

            var currentSafeFileNames = playlist.Tracks
                .Select(t => t.SafeFileName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in snapshotResult.Value)
            {
                if (currentSafeFileNames.Contains(entry.SafeFileName))
                    continue;

                var filePath = Path.Combine(request.inputPath, entry.SafeFileName + ".mp3");
                if (!File.Exists(filePath))
                    continue;

                try
                {
                    File.Delete(filePath);
                }
                catch (Exception ex)
                {
                    errors.Add(ApplicationError.TrackDeletionFailed(entry.SafeFileName, ex));
                }
            }

            FileHelpers.DeletePlaylistSnapshot(request.inputPath, strategyPlatformName);
        }

        var snapshotWriteResult = await FileHelpers.CreatePlaylistSnapshot(request.inputPath, playlist, strategyPlatformName);
        if (snapshotWriteResult.IsFailure)
            return snapshotWriteResult;

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
