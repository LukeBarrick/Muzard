using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Infrastructure.Spotify;

/// <summary>
/// Manages Spotify OAuth tokens using Authorization Code + PKCE flow.
/// Tokens are cached on disk so the user only needs to authenticate once.
/// </summary>
internal sealed class SpotifyAuthService
{
    private readonly SpotifyOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _tokenCachePath;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private CachedSpotifyToken? _inMemoryToken;

    public SpotifyAuthService(IOptions<SpotifyOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _tokenCachePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".djhelper", "spotify-token.json");
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        // Fast path: in-memory token still valid
        if (_inMemoryToken is not null && !_inMemoryToken.IsExpired)
            return _inMemoryToken.AccessToken;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            // Double-check after acquiring lock
            if (_inMemoryToken is not null && !_inMemoryToken.IsExpired)
                return _inMemoryToken.AccessToken;

            // Try loading from disk cache.
            // Require a refresh token — tokens without one came from the old
            // Client Credentials flow and cannot access user-scoped endpoints.
            var diskToken = await TryLoadFromDiskAsync();
            if (diskToken is not null && !diskToken.IsExpired && diskToken.RefreshToken is not null)
            {
                _inMemoryToken = diskToken;
                return diskToken.AccessToken;
            }

            // Try refreshing with the cached refresh token
            var refreshToken = diskToken?.RefreshToken ?? _inMemoryToken?.RefreshToken;
            if (refreshToken is not null)
            {
                var refreshed = await TryRefreshTokenAsync(refreshToken, cancellationToken);
                if (refreshed is not null)
                {
                    _inMemoryToken = refreshed;
                    await SaveToDiskAsync(refreshed);
                    return refreshed.AccessToken;
                }
            }

            // Full PKCE authorization flow — opens the browser
            var newToken = await AuthorizeWithPkceAsync(cancellationToken);
            _inMemoryToken = newToken;
            await SaveToDiskAsync(newToken);
            return newToken.AccessToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<CachedSpotifyToken> AuthorizeWithPkceAsync(CancellationToken cancellationToken)
    {
        // 1. Generate PKCE code_verifier and code_challenge
        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        // 2. Build authorization URL
        var authUrl = "https://accounts.spotify.com/authorize" +
            $"?response_type=code" +
            $"&client_id={Uri.EscapeDataString(_options.ClientId)}" +
            $"&scope={Uri.EscapeDataString("playlist-read-private playlist-read-collaborative")}" +
            $"&redirect_uri={Uri.EscapeDataString(_options.RedirectUri)}" +
            $"&state={Uri.EscapeDataString(state)}" +
            $"&code_challenge_method=S256" +
            $"&code_challenge={Uri.EscapeDataString(codeChallenge)}";

        // 3. Start a local HTTP listener to capture the OAuth callback automatically
        var listenerPrefix = BuildListenerPrefix(_options.RedirectUri);
        using var listener = new HttpListener();
        listener.Prefixes.Add(listenerPrefix);
        listener.Start();

        Console.WriteLine();
        Console.WriteLine("Spotify authentication required.");
        Console.WriteLine("Opening your browser — if it does not open, visit this URL:");
        Console.WriteLine();
        Console.WriteLine(authUrl);
        Console.WriteLine();
        Console.WriteLine("Waiting for Spotify authentication in your browser…");

        OpenBrowser(authUrl);

        // 4. Wait for the browser to redirect back to the local listener (5-minute timeout)
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var linkedCts  = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        HttpListenerContext context;
        try
        {
            context = await listener.GetContextAsync().WaitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException("Timed out waiting for Spotify authentication.");
        }

        var callbackQuery = context.Request.QueryString;

        // 5. Send a success page so the user knows they can close the tab
        var responseHtml = "<html><body><h2>Authentication successful. You may close this tab.</h2></body></html>"u8.ToArray();
        context.Response.ContentType     = "text/html; charset=utf-8";
        context.Response.ContentLength64 = responseHtml.Length;
        await context.Response.OutputStream.WriteAsync(responseHtml, cancellationToken);
        context.Response.Close();
        listener.Stop();
     
        // 6. Validate state and extract code
        if (callbackQuery["state"] != state)
            throw new InvalidOperationException("OAuth state mismatch — the callback URL may be incorrect.");

        var error = callbackQuery["error"];
        if (error is not null)
            throw new InvalidOperationException($"Spotify authorisation denied: {error}");

        var code = callbackQuery["code"]
            ?? throw new InvalidOperationException("No authorisation code found in the callback.");

        // 7. Exchange code for token
        return await ExchangeCodeAsync(code, codeVerifier, cancellationToken);
    }

    private async Task<CachedSpotifyToken> ExchangeCodeAsync(
        string code, string codeVerifier, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "https://accounts.spotify.com/api/token");
        request.Content = new FormUrlEncodedContent(
        [
            new("grant_type",    "authorization_code"),
            new("code",          code),
            new("redirect_uri",  _options.RedirectUri),
            new("client_id",     _options.ClientId),
            new("code_verifier", codeVerifier),
        ]);

        var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var dto = JsonSerializer.Deserialize<SpotifyTokenResponseDto>(json)
            ?? throw new InvalidOperationException("Failed to deserialise token exchange response.");

        return new CachedSpotifyToken(
            dto.AccessToken,
            dto.RefreshToken,
            DateTime.UtcNow.AddSeconds(dto.ExpiresIn - 60));
    }

    private async Task<CachedSpotifyToken?> TryRefreshTokenAsync(
        string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            var request = new HttpRequestMessage(HttpMethod.Post, "https://accounts.spotify.com/api/token");
            request.Content = new FormUrlEncodedContent(
            [
                new("grant_type",    "refresh_token"),
                new("refresh_token", refreshToken),
                new("client_id",     _options.ClientId),
            ]);

            var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var dto = JsonSerializer.Deserialize<SpotifyTokenResponseDto>(json);
            if (dto is null || string.IsNullOrEmpty(dto.AccessToken)) return null;

            return new CachedSpotifyToken(
                dto.AccessToken,
                // Spotify may or may not return a new refresh token; keep the old one if not
                string.IsNullOrEmpty(dto.RefreshToken) ? refreshToken : dto.RefreshToken,
                DateTime.UtcNow.AddSeconds(dto.ExpiresIn - 60));
        }
        catch
        {
            return null;
        }
    }

    private async Task<CachedSpotifyToken?> TryLoadFromDiskAsync()
    {
        try
        {
            if (!File.Exists(_tokenCachePath)) return null;
            var json = await File.ReadAllTextAsync(_tokenCachePath);
            return JsonSerializer.Deserialize<CachedSpotifyToken>(json);
        }
        catch
        {
            return null;
        }
    }

    private async Task SaveToDiskAsync(CachedSpotifyToken token)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_tokenCachePath)!);
            var json = JsonSerializer.Serialize(token);
            await File.WriteAllTextAsync(_tokenCachePath, json);
        }
        catch
        {
            // Non-fatal — user will just need to re-auth next run
        }
    }

    private static void OpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Ignore — user can copy the URL manually
        }
    }

    /// <summary>
    /// Converts a redirect URI like "http://127.0.0.1:5543/callback" into the
    /// HttpListener prefix "http://127.0.0.1:5543/" (path must end with /).
    /// </summary>
    private static string BuildListenerPrefix(string redirectUri)
    {
        var uri = new Uri(redirectUri);
        return $"{uri.Scheme}://{uri.Authority}/";
    }

    private static string GenerateCodeVerifier()
    {
        // 32 random bytes → 43-char base64url string (within 43–128 allowed range)
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Base64UrlEncode(bytes);
    }

    private static string GenerateCodeChallenge(string codeVerifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}

// ── Token cache model ─────────────────────────────────────────────────────────

internal sealed class CachedSpotifyToken
{
    [JsonPropertyName("access_token")]  public string   AccessToken  { get; set; } = string.Empty;
    [JsonPropertyName("refresh_token")] public string?  RefreshToken { get; set; }
    [JsonPropertyName("expires_at")]    public DateTime ExpiresAt    { get; set; }

    [JsonIgnore] public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    [JsonConstructor]
    public CachedSpotifyToken() { }

    public CachedSpotifyToken(string accessToken, string? refreshToken, DateTime expiresAt)
    {
        AccessToken  = accessToken;
        RefreshToken = refreshToken;
        ExpiresAt    = expiresAt;
    }
}

// ── Spotify token response DTO ────────────────────────────────────────────────

internal sealed class SpotifyTokenResponseDto
{
    [JsonPropertyName("access_token")]  public string  AccessToken  { get; set; } = string.Empty;
    [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
    [JsonPropertyName("expires_in")]    public int     ExpiresIn    { get; set; }
}
