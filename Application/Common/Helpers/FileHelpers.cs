using System.Text.Json;
using Application.Playlists.Common;
using Domain.Common.Abstractions;
using Domain.Entities;

public sealed record PlaylistSnapshotEntry(string Id, string SafeFileName);

public static class FileHelpers
{
    private const string SnapshotFileName = "playlist-snapshot.json";

    public static async Task<Result> CreatePlaylistSnapshot(string path, Playlist playlist, string platformName)
    {
        try
        {
            var mp3sOnDisk = Directory.GetFiles(path, "*.mp3")
                .Select(f => Path.GetFileNameWithoutExtension(f))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var entries = playlist.Tracks
                .Where(t => mp3sOnDisk.Contains(t.SafeFileName))
                .Select(t => new PlaylistSnapshotEntry(t.Id, t.SafeFileName))
                .ToList();

            var snapshotPath = Path.Combine(path, ConstructPlatformSpecificFileName(platformName));
            var fileStream = File.Create(snapshotPath);
            await using (fileStream)
            await using (var sw = new StreamWriter(fileStream))
            {
                await sw.WriteAsync(JsonSerializer.Serialize(entries));
            }
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(ApplicationError.CreatePlaylistSnapshot(path, ex));
        }
    }

    public static Result<List<PlaylistSnapshotEntry>> ReadPlaylistSnapshot(string path, string platformName)
    {
        try
        {
            var snapshotPath = Path.Combine(path, ConstructPlatformSpecificFileName(platformName));
            if (!File.Exists(snapshotPath))
                return Result.Failure<List<PlaylistSnapshotEntry>>(ApplicationError.SnapshotNotFound(path));

            var json = File.ReadAllText(snapshotPath);
            var entries = JsonSerializer.Deserialize<List<PlaylistSnapshotEntry>>(json);
            if (entries is null)
                return Result.Failure<List<PlaylistSnapshotEntry>>(ApplicationError.SnapshotNotFound(path));

            return Result.Success(entries);
        }
        catch (Exception ex)
        {
            return Result.Failure<List<PlaylistSnapshotEntry>>(ApplicationError.GetSnapshotFile(path, ex));
        }
    }

    public static Result<string> GetSnapshotFile(string path, string platformName)
    {
        try
        {
            var snapshotPath = Path.Combine(path, ConstructPlatformSpecificFileName(platformName));
            if (!File.Exists(snapshotPath))
                return Result.Failure<string>(ApplicationError.SnapshotNotFound(path));

            return Result.Success(snapshotPath);
        }
        catch (Exception ex)
        {
            return Result.Failure<string>(ApplicationError.GetSnapshotFile(path, ex));
        }
    }

    public static bool DoesSnapshotFileExist(string path, string platformName)
    {
        var snapshotResult = GetSnapshotFile(path, ConstructPlatformSpecificFileName(platformName));

        if(snapshotResult.IsFailure)
            return false;

        return true;
    }

    public static Result DeletePlaylistSnapshot(string path, string platformName)
    {
        try
        {
            File.Delete(Path.Combine(path, ConstructPlatformSpecificFileName(platformName)));
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(ApplicationError.DeletePlaylistSnapshot(path, ex));
        }
    }

    public static string ConstructPlatformSpecificFileName(string platformName)
    {
        return platformName.ToLower() + '-' + SnapshotFileName;
    }
}