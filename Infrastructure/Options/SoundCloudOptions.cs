namespace Infrastructure.Options;

public sealed class SoundCloudOptions
{
    public const string SectionName = "SoundCloud";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Redirect URI registered with the SoundCloud app.
    /// Must use a different port from the Spotify callback (which uses 5543).
    /// </summary>
    public string RedirectUri { get; set; } = "http://127.0.0.1:5544/callback";
}
