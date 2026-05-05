using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Entities;
using Domain.ValueObjects;

namespace Infrastructure.SoundCloud;

/// <summary>
/// Fetches SoundCloud playlists via the SoundCloud Public API.
/// Authorization header: <c>Authorization: OAuth {access_token}</c>
/// Playlist URN format: <c>soundcloud:playlists:{numeric-id}</c>
/// </summary>
internal sealed class SoundCloudPlaylistFetchStrategy : IPlaylistFetchStrategy
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SoundCloudAuthService _authService;

    private const string ApiBase = "https://api.soundcloud.com";

    public string PlatformName => "SoundCloud";

    public SoundCloudPlaylistFetchStrategy(
        IHttpClientFactory httpClientFactory,
        SoundCloudAuthService authService)
    {
        _httpClientFactory = httpClientFactory;
        _authService       = authService;
    }

    public bool CanHandle(string rawUrl) =>
        SoundCloudPlaylistUrl.Create(rawUrl).IsSuccess;

    /// <summary>
    /// Stores the playlist URN (<c>soundcloud:playlists:{id}</c>) in config.
    /// <see cref="CanHandle"/> recognises it on the next sync.
    /// </summary>
    public string BuildConfigUrl(string playlistId) => playlistId;

    public async Task<Result<Playlist>> GetByUrlAsync(string rawUrl, CancellationToken cancellationToken = default)
    {
        var urlResult = SoundCloudPlaylistUrl.Create(rawUrl);
        if (urlResult.IsFailure)
            return Result.Failure<Playlist>(urlResult.Error);

        try
        {
            var client = await CreateAuthenticatedClientAsync(cancellationToken);

            // For HTTP URLs, resolve to canonical API resource first
            string playlistUrn;
            if (!urlResult.Value.IsUrn)
            {
                var resolved = await ResolveUrlAsync(client, rawUrl, cancellationToken);
                if (resolved.IsFailure)
                    return Result.Failure<Playlist>(resolved.Error);
                playlistUrn = resolved.Value;
            }
            else
            {
                playlistUrn = urlResult.Value.PlaylistUrn;
            }

            // Fetch playlist metadata (without tracks to avoid truncation)
            var playlistResponse = await client.GetAsync(
                $"{ApiBase}/playlists/{Uri.EscapeDataString(playlistUrn)}?show_tracks=false",
                cancellationToken);

            if (playlistResponse.StatusCode == HttpStatusCode.Unauthorized)
                return Result.Failure<Playlist>(SoundCloudErrors.Unauthorized);
            if (playlistResponse.StatusCode == HttpStatusCode.NotFound)
                return Result.Failure<Playlist>(SoundCloudErrors.NotFound);

            playlistResponse.EnsureSuccessStatusCode();

            var playlistJson = await playlistResponse.Content.ReadAsStringAsync(cancellationToken);
            var playlistData = JsonSerializer.Deserialize<SoundCloudPlaylistDto>(playlistJson)
                ?? throw new InvalidOperationException("Failed to deserialise SoundCloud playlist response.");

            var tracks = await CollectTracksAsync(client, playlistUrn, cancellationToken);

            var playlist = Playlist.Create(
                playlistData.Urn ?? playlistUrn,
                playlistData.Title ?? "Unknown Playlist",
                tracks);

            return Result.Success(playlist);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Result.Failure<Playlist>(SoundCloudErrors.Unauthorized);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return Result.Failure<Playlist>(SoundCloudErrors.NotFound);
        }
        catch (Exception ex)
        {
            return Result.Failure<Playlist>(
                new Error(SoundCloudErrors.ApiError.Code, $"{SoundCloudErrors.ApiError.Message} {ex.Message}"));
        }
    }

    public async Task<Result<IReadOnlyList<Playlist>>> GetUserPlaylistsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var client = await CreateAuthenticatedClientAsync(cancellationToken);
            var playlists = new List<Playlist>();

            // GET /me/playlists — returns playlist info + tracks (tracks omitted for speed)
            string? nextHref = $"{ApiBase}/me/playlists?linked_partitioning=true&limit=50&show_tracks=false";

            while (nextHref is not null)
            {
                var response = await client.GetAsync(nextHref, cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    return Result.Failure<IReadOnlyList<Playlist>>(SoundCloudErrors.Unauthorized);

                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                var page = JsonSerializer.Deserialize<SoundCloudPlaylistsPageDto>(json)
                    ?? throw new InvalidOperationException("Failed to deserialise SoundCloud playlists page.");

                if (page.Collection is not null)
                {
                    foreach (var item in page.Collection)
                    {
                        playlists.Add(Playlist.Create(
                            item.Urn ?? item.Id?.ToString() ?? string.Empty,
                            item.Title ?? "Unknown Playlist",
                            []));
                    }
                }

                nextHref = page.NextHref;
            }

            return Result.Success<IReadOnlyList<Playlist>>(playlists);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Result.Failure<IReadOnlyList<Playlist>>(SoundCloudErrors.Unauthorized);
        }
        catch (Exception ex)
        {
            return Result.Failure<IReadOnlyList<Playlist>>(
                new Error(SoundCloudErrors.ApiError.Code, $"{SoundCloudErrors.ApiError.Message} {ex.Message}"));
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<HttpClient> CreateAuthenticatedClientAsync(CancellationToken cancellationToken)
    {
        var token  = await _authService.GetAccessTokenAsync(cancellationToken);
        var client = _httpClientFactory.CreateClient();
        // SoundCloud requires "OAuth" scheme, not "Bearer"
        client.DefaultRequestHeaders.Add("Authorization", $"OAuth {token}");
        return client;
    }

    /// <summary>
    /// Calls <c>GET /resolve?url={rawUrl}</c> which returns a 302 redirect to the
    /// canonical API resource URL. Extracts the playlist URN from the Location header.
    /// </summary>
    private static async Task<Result<string>> ResolveUrlAsync(
        HttpClient client, string rawUrl, CancellationToken cancellationToken)
    {
        // Disable auto-redirect so we can read the Location header ourselves
        var handler     = new HttpClientHandler { AllowAutoRedirect = false };
        var tempClient  = new HttpClient(handler);
        tempClient.DefaultRequestHeaders.Add("Authorization",
            client.DefaultRequestHeaders.GetValues("Authorization").First());

        var resolveUrl = $"{ApiBase}/resolve?url={Uri.EscapeDataString(rawUrl)}";
        var response   = await tempClient.GetAsync(resolveUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Found || response.StatusCode == HttpStatusCode.MovedPermanently)
        {
            var location = response.Headers.Location?.ToString();
            if (location is null)
                return Result.Failure<string>(SoundCloudErrors.NotFound);

            // Extract the URN from the Location, e.g. /playlists/soundcloud:playlists:12345
            var uri      = new Uri(location);
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var urnIndex = Array.FindIndex(segments, s => s.StartsWith("soundcloud:playlists:", StringComparison.OrdinalIgnoreCase));
            if (urnIndex >= 0)
                return Result.Success(segments[urnIndex]);

            // Fallback: return last path segment as the resource identifier
            return Result.Success(segments[^1]);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
            return Result.Failure<string>(SoundCloudErrors.NotFound);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return Result.Failure<string>(SoundCloudErrors.Unauthorized);

        return Result.Failure<string>(SoundCloudErrors.ApiError);
    }

    private static async Task<List<Track>> CollectTracksAsync(
        HttpClient client, string playlistUrn, CancellationToken cancellationToken)
    {
        var tracks = new List<Track>();
        string? nextHref = $"{ApiBase}/playlists/{Uri.EscapeDataString(playlistUrn)}/tracks?linked_partitioning=true&limit=50";

        while (nextHref is not null)
        {
            var response = await client.GetAsync(nextHref, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"SoundCloud returned {(int)response.StatusCode} for tracks page. Body: {body}",
                    null, response.StatusCode);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var page = JsonSerializer.Deserialize<SoundCloudTracksPageDto>(json)
                ?? throw new InvalidOperationException("Failed to deserialise SoundCloud tracks page.");

            if (page.Collection is not null)
            {
                foreach (var t in page.Collection)
                {
                    if (t.Urn is null) continue;

                    // Prefer metadata_artist if set, fall back to uploader username
                    var artist = !string.IsNullOrWhiteSpace(t.MetadataArtist)
                        ? t.MetadataArtist
                        : t.User?.Username ?? "Unknown Artist";

                    tracks.Add(Track.Create(
                        t.Urn,
                        t.Title ?? "Unknown Title",
                        artist,
                        TimeSpan.FromMilliseconds(t.Duration),
                        t.PermalinkUrl));
                }
            }

            nextHref = page.NextHref;
        }

        return tracks;
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

internal sealed class SoundCloudPlaylistDto
{
    [JsonPropertyName("urn")]   public string? Urn   { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
}

internal sealed class SoundCloudPlaylistsPageDto
{
    [JsonPropertyName("collection")] public List<SoundCloudPlaylistSummaryDto>? Collection { get; set; }
    [JsonPropertyName("next_href")]  public string?                              NextHref   { get; set; }
}

internal sealed class SoundCloudPlaylistSummaryDto
{
    [JsonPropertyName("urn")]   public string? Urn   { get; set; }
    [JsonPropertyName("id")]    public long?   Id    { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
}

internal sealed class SoundCloudTracksPageDto
{
    [JsonPropertyName("collection")] public List<SoundCloudTrackDto>? Collection { get; set; }
    [JsonPropertyName("next_href")]  public string?                    NextHref   { get; set; }
}

internal sealed class SoundCloudTrackDto
{
    [JsonPropertyName("urn")]             public string?              Urn            { get; set; }
    [JsonPropertyName("title")]           public string?              Title          { get; set; }
    [JsonPropertyName("duration")]        public int                  Duration       { get; set; }
    [JsonPropertyName("metadata_artist")] public string?              MetadataArtist { get; set; }
    [JsonPropertyName("permalink_url")]   public string?              PermalinkUrl   { get; set; }
    [JsonPropertyName("user")]            public SoundCloudUserDto?   User           { get; set; }
}

internal sealed class SoundCloudUserDto
{
    [JsonPropertyName("username")] public string? Username { get; set; }
}
