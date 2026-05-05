using Domain.Common.Abstractions;

namespace Application.Playlists.Common;

public static class ApplicationError {
    public static Error FileAlreadyExists(string path) => new Error("Error.FileAlreadyExists", $"This file already exists at {path}.");
    public static Error NoFilesExist(string path) => new Error("Error.NoFilesExist", $"No files exist at directory {path}");

    public static Error CreatePlaylistSnapshot(string path, Exception exception) => new Error("Error.CreatingPlaylistSnapshot", $"Failed to playlist snapshot at {path} with exception: {exception.Message}"); 
    public static Error DeletePlaylistSnapshot(string path, Exception exception) => new Error("Error.DeletePlaylistSnapshot", $"Failed to delete playlist snapshot at {path} with exception: {exception.Message}."); 
    public static Error GetSnapshotFile(string path, Exception exception) => new Error("Error.GetPlaylistSnapshotFile", $"Failed to get snapshot file from {path} with exception: {exception.Message}");
    public static Error SnapshotNotFound(string path) => new Error("Error.SnapshotNotFound", $"No snapshot file found at {path}.");
    public static Error TrackDeletionFailed(string fileName, Exception exception) => new Error("Error.TrackDeletionFailed", $"Failed to delete track file '{fileName}' with exception: {exception.Message}.");
    public static Error PlaylistNotFoundByName(string name) => new Error("Error.PlaylistNotFoundByName", $"No Spotify playlist named '{name}' was found in your library.");
}