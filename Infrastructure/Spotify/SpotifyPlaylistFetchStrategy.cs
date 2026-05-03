using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Entities;
using Domain.ValueObjects;
using Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Infrastructure.Spotify;

internal sealed class SpotifyPlaylistFetchStrategy : IPlaylistFetchStrategy
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SpotifyAuthService _authService;
    private readonly SpotifyOptions _options;

    public string PlatformName => "Spotify";

    public SpotifyPlaylistFetchStrategy(
        IHttpClientFactory httpClientFactory,
        SpotifyAuthService authService,
        IOptions<SpotifyOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _authService = authService;
        _options = options.Value;
    }

    public bool CanHandle(string rawUrl) =>
        SpotifyPlaylistUrl.Create(rawUrl).IsSuccess;

    public string BuildConfigUrl(string playlistId) =>
        $"https://open.spotify.com/playlist/{playlistId}";

    public async Task<Result<Playlist>> GetByUrlAsync(string rawUrl, CancellationToken cancellationToken = default)
    {
        var urlResult = SpotifyPlaylistUrl.Create(rawUrl);
        if (urlResult.IsFailure)
            return Result.Failure<Playlist>(urlResult.Error);

        try
        {
            var token = await _authService.GetAccessTokenAsync(cancellationToken);
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var marketQuery = string.IsNullOrWhiteSpace(_options.Market)
                ? ""
                : $"?market={Uri.EscapeDataString(_options.Market)}";

            var playlistResponse = await client.GetAsync(
                $"https://api.spotify.com/v1/playlists/{urlResult.Value.PlaylistId}{marketQuery}",
                cancellationToken);

            if (playlistResponse.StatusCode == HttpStatusCode.Unauthorized)
                return Result.Failure<Playlist>(PlaylistErrors.Unauthorized);

            if (playlistResponse.StatusCode == HttpStatusCode.NotFound)
                return Result.Failure<Playlist>(PlaylistErrors.NotFound);

            playlistResponse.EnsureSuccessStatusCode();

            var playlistJson = await playlistResponse.Content.ReadAsStringAsync(cancellationToken);
            var playlistData = JsonSerializer.Deserialize<SpotifyPlaylistDto>(playlistJson)
                ?? throw new InvalidOperationException("Failed to deserialise playlist response.");

            var tracks = await CollectTracksAsync(client, urlResult.Value.PlaylistId, _options.Market, cancellationToken);

            var playlist = Playlist.Create(playlistData.Id, playlistData.Name ?? "Unknown Playlist", tracks);
            return Result.Success(playlist);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Result.Failure<Playlist>(PlaylistErrors.Unauthorized);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return Result.Failure<Playlist>(PlaylistErrors.NotFound);
        }
        catch (Exception ex)
        {
            return Result.Failure<Playlist>(
                new Error(PlaylistErrors.ApiError.code, $"{PlaylistErrors.ApiError.message} {ex.Message}"));
        }
    }

    public async Task<Result<IReadOnlyList<Playlist>>> GetUserPlaylistsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var token = await _authService.GetAccessTokenAsync(cancellationToken);
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var playlists = new List<Playlist>();
            const int limit = 50;
            int offset = 0;

            while (true)
            {
                var pageUrl = $"https://api.spotify.com/v1/me/playlists?limit={limit}&offset={offset}";
                var response = await client.GetAsync(pageUrl, cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    return Result.Failure<IReadOnlyList<Playlist>>(PlaylistErrors.Unauthorized);

                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                var page = JsonSerializer.Deserialize<SpotifyUserPlaylistsPageDto>(json)
                    ?? throw new InvalidOperationException("Failed to deserialise user playlists response.");

                if (page.Items is null || page.Items.Count == 0)
                    break;

                foreach (var item in page.Items)
                    playlists.Add(Playlist.Create(item.Id, item.Name ?? "Unknown Playlist", []));

                if (page.Next is null) break;
                offset += page.Items.Count;
            }

            return Result.Success<IReadOnlyList<Playlist>>(playlists);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Result.Failure<IReadOnlyList<Playlist>>(PlaylistErrors.Unauthorized);
        }
        catch (Exception ex)
        {
            return Result.Failure<IReadOnlyList<Playlist>>(
                new Error(PlaylistErrors.ApiError.code, $"{PlaylistErrors.ApiError.message} {ex.Message}"));
        }
    }

    private static async Task<List<Track>> CollectTracksAsync(
        HttpClient client, string playlistId, string market, CancellationToken cancellationToken)
    {
        var tracks = new List<Track>();
        const int limit = 50;
        int offset = 0;

        while (true)
        {
            var marketParam = string.IsNullOrWhiteSpace(market) ? "" : $"&market={Uri.EscapeDataString(market)}";
            var pageUrl = $"https://api.spotify.com/v1/playlists/{playlistId}/items?limit={limit}&offset={offset}{marketParam}";

            var response = await client.GetAsync(pageUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"Spotify returned {(int)response.StatusCode} for tracks page. Body: {errorBody}",
                    null, response.StatusCode);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var page = JsonSerializer.Deserialize<SpotifyTracksPageDto>(json)
                ?? throw new InvalidOperationException("Failed to deserialise tracks page response.");

            if (page.Items is null || page.Items.Count == 0)
                break;

            foreach (var item in page.Items)
            {
                if (item.IsLocal) continue;

                var trackData = item.Item ?? item.Track;
                if (trackData is null || trackData.Type != "track")
                    continue;

                var artist = trackData.Artists?.FirstOrDefault()?.Name ?? "Unknown Artist";
                tracks.Add(Track.Create(
                    trackData.Id,
                    trackData.Name ?? "Unknown Title",
                    artist,
                    TimeSpan.FromMilliseconds(trackData.DurationMs)));
            }

            if (page.Next is null) break;
            offset += page.Items.Count;
        }

        return tracks;
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────

internal sealed class SpotifyPlaylistDto
{
    [JsonPropertyName("id")]   public string  Id   { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string? Name { get; set; }
}

internal sealed class SpotifyTracksPageDto
{
    [JsonPropertyName("items")] public List<SpotifyPlaylistItemDto>? Items { get; set; }
    [JsonPropertyName("next")]  public string?                        Next  { get; set; }
}

internal sealed class SpotifyPlaylistItemDto
{
    [JsonPropertyName("is_local")] public bool             IsLocal { get; set; }
    [JsonPropertyName("item")]     public SpotifyTrackDto? Item    { get; set; }
    [JsonPropertyName("track")]    public SpotifyTrackDto? Track   { get; set; }
}

internal sealed class SpotifyTrackDto
{
    [JsonPropertyName("id")]          public string                  Id         { get; set; } = string.Empty;
    [JsonPropertyName("name")]        public string?                 Name       { get; set; }
    [JsonPropertyName("duration_ms")] public int                     DurationMs { get; set; }
    [JsonPropertyName("type")]        public string                  Type       { get; set; } = string.Empty;
    [JsonPropertyName("artists")]     public List<SpotifyArtistDto>? Artists    { get; set; }
}

internal sealed class SpotifyArtistDto
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
}

internal sealed class SpotifyUserPlaylistsPageDto
{
    [JsonPropertyName("items")] public List<SpotifyUserPlaylistItemDto>? Items { get; set; }
    [JsonPropertyName("next")]  public string?                            Next  { get; set; }
}

internal sealed class SpotifyUserPlaylistItemDto
{
    [JsonPropertyName("id")]   public string  Id   { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string? Name { get; set; }
}
