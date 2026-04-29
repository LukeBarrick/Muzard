namespace Infrastructure.Options;

public sealed class SpotifyOptions
{
    public const string SectionName = "Spotify";
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = "http://127.0.0.1:5543/callback";

    /// <summary>
    /// ISO 3166-1 alpha-2 market code (e.g. "GB", "US").
    /// Without this, Spotify may consider some tracks unavailable.
    /// </summary>
    public string Market { get; set; } = string.Empty;
}
