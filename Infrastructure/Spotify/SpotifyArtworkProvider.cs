using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Infrastructure.Artwork;
using Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Infrastructure.Spotify;

internal sealed class SpotifyArtworkProvider : IArtworkProvider
{
    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromMilliseconds(350);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SpotifyAuthService _authService;
    private readonly SpotifyOptions _options;
    private readonly SemaphoreSlim _throttle = new(1, 1);
    private DateTime _lastRequestUtc = DateTime.MinValue;

    public string PlatformName => "Spotify";

    public SpotifyArtworkProvider(
        IHttpClientFactory httpClientFactory,
        SpotifyAuthService authService,
        IOptions<SpotifyOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _authService = authService;
        _options = options.Value;
    }

    public async Task<Result<ArtworkImage>> GetArtworkAsync(string trackId, CancellationToken cancellationToken = default)
    {
        string? imageUrl;

        try
        {
            await ThrottleAsync(cancellationToken);
            var token = await _authService.GetAccessTokenAsync(cancellationToken);
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var marketQuery = string.IsNullOrWhiteSpace(_options.Market)
                ? ""
                : $"?market={Uri.EscapeDataString(_options.Market)}";

            using var response = await RateLimitedRequest.GetAsync(
                client,
                $"https://api.spotify.com/v1/tracks/{Uri.EscapeDataString(trackId)}{marketQuery}",
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return Result.Failure<ArtworkImage>(ArtworkErrors.Unauthorized);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result.Failure<ArtworkImage>(ArtworkErrors.TrackNotFound);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return Result.Failure<ArtworkImage>(
                    ArtworkErrors.RateLimited(RateLimitedRequest.GetRetryAfter(response)));

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var track = JsonSerializer.Deserialize<SpotifyTrackArtworkDto>(json);

            // Spotify lists images widest first
            imageUrl = track?.Album?.Images?
                .Where(i => !string.IsNullOrWhiteSpace(i.Url))
                .OrderByDescending(i => i.Width ?? 0)
                .Select(i => i.Url)
                .FirstOrDefault();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result.Failure<ArtworkImage>(ArtworkErrors.FetchFailed(ex.Message));
        }

        if (imageUrl is null)
            return Result.Failure<ArtworkImage>(ArtworkErrors.NotAvailable);

        return await ArtworkImageDownloader.DownloadAsync(_httpClientFactory, imageUrl, cancellationToken);
    }

    // Spaces out Spotify API calls so a first sync of a large playlist doesn't burst past the rate limit
    private async Task ThrottleAsync(CancellationToken cancellationToken)
    {
        await _throttle.WaitAsync(cancellationToken);
        try
        {
            var wait = _lastRequestUtc + MinRequestInterval - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken);

            _lastRequestUtc = DateTime.UtcNow;
        }
        finally
        {
            _throttle.Release();
        }
    }
}

internal sealed class SpotifyTrackArtworkDto
{
    [JsonPropertyName("album")] public SpotifyAlbumArtworkDto? Album { get; set; }
}

internal sealed class SpotifyAlbumArtworkDto
{
    [JsonPropertyName("images")] public List<SpotifyImageDto>? Images { get; set; }
}

internal sealed class SpotifyImageDto
{
    [JsonPropertyName("url")]   public string? Url   { get; set; }
    [JsonPropertyName("width")] public int?    Width { get; set; }
}
