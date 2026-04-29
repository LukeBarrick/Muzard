using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Repositories;
using Domain.ValueObjects;
using MediatR;

namespace Application.Playlists.Commands.RemoveLocalTracks;

internal sealed class RemoveLocalTracksCommandHandler : IRequestHandler<RemoveLocalTracksCommand, Result>
{
    private readonly IPlaylistRepository _playlistRepository;

    public RemoveLocalTracksCommandHandler(IPlaylistRepository playlistRepository)
    {
        _playlistRepository = playlistRepository;
    }

    public async Task<Result> Handle(RemoveLocalTracksCommand request, CancellationToken ct)
    {
        var urlResult = SpotifyPlaylistUrl.Create(request.playlistUrl);
        if (urlResult.IsFailure)
            return urlResult;

        var playlistResult = await _playlistRepository.GetByUrlAsync(urlResult.Value, ct);
        if (playlistResult.IsFailure)
            return playlistResult;

        var playlist = playlistResult.Value;
        var errors = new List<Error>();

        if (FileHelpers.DoesSnapshotFileExist(request.inputPath))
        {
            var snapshotResult = FileHelpers.ReadPlaylistSnapshot(request.inputPath);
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

            FileHelpers.DeletePlaylistSnapshot(request.inputPath);
        }

        var snapshotWriteResult = await FileHelpers.CreatePlaylistSnapshot(request.inputPath, playlist);
        if (snapshotWriteResult.IsFailure)
            return snapshotWriteResult;

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
