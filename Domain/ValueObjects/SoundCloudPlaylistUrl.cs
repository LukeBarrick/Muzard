using Domain.Abstractions;
using Domain.Common.Abstractions;

namespace Domain.ValueObjects;

/// <summary>
/// Represents a validated SoundCloud playlist URL or URN.
/// Accepted formats:
///   soundcloud:playlists:{id}
///   https://soundcloud.com/{user}/sets/{set-slug}
///   https://soundcloud.com/{user}/{set-slug}   (resolved via /resolve)
///   https://on.soundcloud.com/{short-code}
/// </summary>
public sealed class SoundCloudPlaylistUrl
{
    /// <summary>The original raw value as supplied by the user or config.</summary>
    public string Value { get; }

    /// <summary>
    /// The playlist URN in the form <c>soundcloud:playlists:{numeric-id}</c>
    /// if it was extractable from the input directly.
    /// For HTTP URLs that require server-side resolution, this is the raw URL.
    /// </summary>
    public string PlaylistUrn { get; }

    private SoundCloudPlaylistUrl(string value, string playlistUrn)
    {
        Value = value;
        PlaylistUrn = playlistUrn;
    }

    public static Result<SoundCloudPlaylistUrl> Create(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Result.Failure<SoundCloudPlaylistUrl>(SoundCloudErrors.InvalidUrl);

        var trimmed = url.Trim();

        // URN form: soundcloud:playlists:{numeric-id}
        if (trimmed.StartsWith("soundcloud:playlists:", StringComparison.OrdinalIgnoreCase))
        {
            var id = trimmed["soundcloud:playlists:".Length..].Trim();
            if (string.IsNullOrWhiteSpace(id))
                return Result.Failure<SoundCloudPlaylistUrl>(SoundCloudErrors.InvalidUrl);
            return Result.Success(new SoundCloudPlaylistUrl(trimmed, trimmed));
        }

        // HTTP/HTTPS form — must be a soundcloud.com or on.soundcloud.com URL
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var host = uri.Host.ToLowerInvariant();
            if (host is "soundcloud.com" or "www.soundcloud.com" or "on.soundcloud.com")
                return Result.Success(new SoundCloudPlaylistUrl(trimmed, trimmed));
        }

        return Result.Failure<SoundCloudPlaylistUrl>(SoundCloudErrors.InvalidUrl);
    }

    /// <summary>Returns true if the URN is already in <c>soundcloud:playlists:{id}</c> form
    /// and does not require server-side URL resolution.</summary>
    public bool IsUrn => Value.StartsWith("soundcloud:playlists:", StringComparison.OrdinalIgnoreCase);
}
