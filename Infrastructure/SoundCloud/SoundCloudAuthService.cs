using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Infrastructure.SoundCloud;

/// <summary>
/// Manages SoundCloud OAuth 2.1 + PKCE tokens.
/// SoundCloud issues single-use refresh tokens — the new refresh token returned
/// with every token refresh must always be persisted.
/// Authorization header format: <c>Authorization: OAuth {access_token}</c>
/// </summary>
internal sealed class SoundCloudAuthService
{
    private readonly SoundCloudOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _tokenCachePath;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private CachedSoundCloudToken? _inMemoryToken;

    private const string AuthorizeUrl = "https://secure.soundcloud.com/authorize";
    private const string TokenUrl     = "https://secure.soundcloud.com/oauth/token";

    public SoundCloudAuthService(IOptions<SoundCloudOptions> options, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _httpClientFactory = httpClientFactory;
        _tokenCachePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".djhelper", "soundcloud-token.json");
    }

    /// <summary>
    /// Returns a valid access token, refreshing or re-authorising as needed.
    /// </summary>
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

            var diskToken = await TryLoadFromDiskAsync();
            if (diskToken is not null && !diskToken.IsExpired && diskToken.RefreshToken is not null)
            {
                _inMemoryToken = diskToken;
                return diskToken.AccessToken;
            }

            // Try refreshing with the stored refresh token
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

    private async Task<CachedSoundCloudToken> AuthorizeWithPkceAsync(CancellationToken cancellationToken)
    {
        var codeVerifier  = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);
        var state         = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        var authUrl = AuthorizeUrl +
            $"?response_type=code" +
            $"&client_id={Uri.EscapeDataString(_options.ClientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(_options.RedirectUri)}" +
            $"&code_challenge_method=S256" +
            $"&code_challenge={Uri.EscapeDataString(codeChallenge)}" +
            $"&state={Uri.EscapeDataString(state)}" +
            $"&scope=default";

        var listenerPrefix = BuildListenerPrefix(_options.RedirectUri);
        using var listener = new HttpListener();
        listener.Prefixes.Add(listenerPrefix);
        listener.Start();

        Console.WriteLine();
        Console.WriteLine("SoundCloud authentication required.");
        Console.WriteLine("Opening your browser — if it does not open, visit this URL:");
        Console.WriteLine();
        Console.WriteLine(authUrl);
        Console.WriteLine();
        Console.WriteLine("Waiting for SoundCloud authentication in your browser…");

        OpenBrowser(authUrl);

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var linkedCts  = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        HttpListenerContext context;
        try
        {
            context = await listener.GetContextAsync().WaitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException("Timed out waiting for SoundCloud authentication.");
        }

        var callbackQuery = context.Request.QueryString;

        var responseHtml = "<html><body><h2>Authentication successful. You may close this tab.</h2></body></html>"u8.ToArray();
        context.Response.ContentType     = "text/html; charset=utf-8";
        context.Response.ContentLength64 = responseHtml.Length;
        await context.Response.OutputStream.WriteAsync(responseHtml, cancellationToken);
        context.Response.Close();
        listener.Stop();

        if (callbackQuery["state"] != state)
            throw new InvalidOperationException("OAuth state mismatch — the callback URL may be incorrect.");

        var error = callbackQuery["error"];
        if (error is not null)
            throw new InvalidOperationException($"SoundCloud authorisation denied: {error}");

        var code = callbackQuery["code"]
            ?? throw new InvalidOperationException("No authorisation code found in the callback.");

        return await ExchangeCodeAsync(code, codeVerifier, cancellationToken);
    }

    private async Task<CachedSoundCloudToken> ExchangeCodeAsync(
        string code, string codeVerifier, CancellationToken cancellationToken)
    {
        var client  = _httpClientFactory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
        request.Content = new FormUrlEncodedContent(
        [
            new("grant_type",    "authorization_code"),
            new("client_id",     _options.ClientId),
            new("client_secret", _options.ClientSecret),
            new("code",          code),
            new("redirect_uri",  _options.RedirectUri),
            new("code_verifier", codeVerifier),
        ]);

        var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var dto = JsonSerializer.Deserialize<SoundCloudTokenResponseDto>(json)
            ?? throw new InvalidOperationException("Failed to deserialise SoundCloud token exchange response.");

        return new CachedSoundCloudToken(
            dto.AccessToken,
            dto.RefreshToken,
            DateTime.UtcNow.AddSeconds(dto.ExpiresIn - 60));
    }

    private async Task<CachedSoundCloudToken?> TryRefreshTokenAsync(
        string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            var client  = _httpClientFactory.CreateClient();
            var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
            request.Content = new FormUrlEncodedContent(
            [
                new("grant_type",    "refresh_token"),
                new("client_id",     _options.ClientId),
                new("client_secret", _options.ClientSecret),
                new("refresh_token", refreshToken),
            ]);

            var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var dto  = JsonSerializer.Deserialize<SoundCloudTokenResponseDto>(json);
            if (dto is null || string.IsNullOrEmpty(dto.AccessToken)) return null;

            // SoundCloud issues single-use refresh tokens — always use the new one.
            var newRefreshToken = string.IsNullOrEmpty(dto.RefreshToken) ? refreshToken : dto.RefreshToken;

            return new CachedSoundCloudToken(
                dto.AccessToken,
                newRefreshToken,
                DateTime.UtcNow.AddSeconds(dto.ExpiresIn - 60));
        }
        catch
        {
            return null;
        }
    }

    private async Task<CachedSoundCloudToken?> TryLoadFromDiskAsync()
    {
        try
        {
            if (!File.Exists(_tokenCachePath)) return null;
            var json = await File.ReadAllTextAsync(_tokenCachePath);
            return JsonSerializer.Deserialize<CachedSoundCloudToken>(json);
        }
        catch
        {
            return null;
        }
    }

    private async Task SaveToDiskAsync(CachedSoundCloudToken token)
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

    private static string BuildListenerPrefix(string redirectUri)
    {
        var uri = new Uri(redirectUri);
        return $"{uri.Scheme}://{uri.Authority}/";
    }

    private static string GenerateCodeVerifier()
    {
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

internal sealed class CachedSoundCloudToken
{
    [JsonPropertyName("access_token")]  public string   AccessToken  { get; set; } = string.Empty;
    [JsonPropertyName("refresh_token")] public string?  RefreshToken { get; set; }
    [JsonPropertyName("expires_at")]    public DateTime ExpiresAt    { get; set; }

    [JsonIgnore] public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    [JsonConstructor]
    public CachedSoundCloudToken() { }

    public CachedSoundCloudToken(string accessToken, string? refreshToken, DateTime expiresAt)
    {
        AccessToken  = accessToken;
        RefreshToken = refreshToken;
        ExpiresAt    = expiresAt;
    }
}

// ── SoundCloud token response DTO ─────────────────────────────────────────────

internal sealed class SoundCloudTokenResponseDto
{
    [JsonPropertyName("access_token")]  public string  AccessToken  { get; set; } = string.Empty;
    [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
    [JsonPropertyName("expires_in")]    public int     ExpiresIn    { get; set; }
}
