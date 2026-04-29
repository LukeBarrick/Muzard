using Domain.Abstractions;
using Domain.Common.Abstractions;

namespace Domain.ValueObjects;

public sealed class SpotifyPlaylistUrl
{
    public string Value { get; }
    public string PlaylistId { get; }

    private SpotifyPlaylistUrl(string value, string playlistId)
    {
        Value = value;
        PlaylistId = playlistId;
    }

    public static Result<SpotifyPlaylistUrl> Create(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Result.Failure<SpotifyPlaylistUrl>(PlaylistErrors.InvalidUrl);

        // Accepted formats:
        //   https://open.spotify.com/playlist/{id}
        //   https://open.spotify.com/playlist/{id}?si=...
        //   spotify:playlist:{id}
        string? playlistId = ExtractPlaylistId(url);

        if (playlistId is null)
            return Result.Failure<SpotifyPlaylistUrl>(PlaylistErrors.InvalidUrl);

        return Result.Success(new SpotifyPlaylistUrl(url, playlistId));
    }

    private static string? ExtractPlaylistId(string url)
    {
        // URI form: spotify:playlist:{id}
        if (url.StartsWith("spotify:playlist:", StringComparison.OrdinalIgnoreCase))
        {
            var id = url["spotify:playlist:".Length..].Split('?')[0].Trim();
            return string.IsNullOrWhiteSpace(id) ? null : id;
        }

        // HTTP form: https://open.spotify.com/playlist/{id}
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            int playlistIndex = Array.IndexOf(segments, "playlist");
            if (playlistIndex >= 0 && playlistIndex + 1 < segments.Length)
                return segments[playlistIndex + 1];
        }

        return null;
    }
}
