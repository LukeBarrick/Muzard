using Domain.Common.Abstractions;

namespace Domain.Abstractions;

public static class PlaylistErrors
{
    public static readonly Error InvalidUrl = new("Playlist.InvalidUrl", "The provided Spotify playlist URL is not valid.");
    public static readonly Error NotFound = new("Playlist.NotFound", "The playlist could not be found. It may be private or deleted.");
    public static readonly Error Unauthorized = new("Playlist.Unauthorized", "Unable to authenticate with the Spotify API. Check your client credentials.");
    public static readonly Error ApiError = new("Playlist.ApiError", "An error occurred while communicating with the Spotify API.");
}
