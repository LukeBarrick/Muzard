using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Infrastructure.Artwork;

namespace Infrastructure.SoundCloud;

internal sealed class SoundCloudArtworkProvider : IArtworkProvider
{
    private const string ApiBase = "https://api.soundcloud.com";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SoundCloudAuthService _authService;

    public string PlatformName => "SoundCloud";

    public SoundCloudArtworkProvider(
        IHttpClientFactory httpClientFactory,
        SoundCloudAuthService authService)
    {
        _httpClientFactory = httpClientFactory;
        _authService = authService;
    }

    public async Task<Result<ArtworkImage>> GetArtworkAsync(string trackId, CancellationToken cancellationToken = default)
    {
        string? imageUrl;

        try
        {
            var token = await _authService.GetAccessTokenAsync(cancellationToken);
            var client = _httpClientFactory.CreateClient();
            // SoundCloud requires "OAuth" scheme, not "Bearer"
            client.DefaultRequestHeaders.Add("Authorization", $"OAuth {token}");

            using var response = await RateLimitedRequest.GetAsync(
                client,
                $"{ApiBase}/tracks/{Uri.EscapeDataString(trackId)}",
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
            var track = JsonSerializer.Deserialize<SoundCloudTrackArtworkDto>(json);

            var rawUrl = !string.IsNullOrWhiteSpace(track?.ArtworkUrl)
                ? track.ArtworkUrl
                : track?.User?.AvatarUrl;

            // SoundCloud serves a 100x100 "-large" image by default; "-t500x500" is the largest stable size
            imageUrl = string.IsNullOrWhiteSpace(rawUrl)
                ? null
                : rawUrl.Replace("-large.", "-t500x500.", StringComparison.OrdinalIgnoreCase);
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
}

internal sealed class SoundCloudTrackArtworkDto
{
    [JsonPropertyName("artwork_url")] public string?                      ArtworkUrl { get; set; }
    [JsonPropertyName("user")]        public SoundCloudUserArtworkDto?    User       { get; set; }
}

internal sealed class SoundCloudUserArtworkDto
{
    [JsonPropertyName("avatar_url")] public string? AvatarUrl { get; set; }
}
