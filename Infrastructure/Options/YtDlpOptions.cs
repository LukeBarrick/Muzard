namespace Infrastructure.Options;

public sealed class YtDlpOptions
{
    public const string SectionName = "YtDlp";

    /// <summary>
    /// Full path to the yt-dlp executable. Leave empty to use PATH.
    /// </summary>
    public string BinaryPath { get; set; } = string.Empty;

    /// <summary>
    /// Full path to the ffmpeg executable. Leave empty to use PATH.
    /// </summary>
    public string FfmpegPath { get; set; } = string.Empty;

    /// <summary>
    /// Pass cookies from a browser profile (e.g. "chrome", "firefox", "edge").
    /// Maps to yt-dlp's --cookies-from-browser flag. Leave empty to skip.
    /// </summary>
    public string CookiesFromBrowser { get; set; } = string.Empty;

    /// <summary>
    /// Path to a Netscape-format cookies file.
    /// Maps to yt-dlp's --cookies flag. Leave empty to skip.
    /// </summary>
    public string CookiesFile { get; set; } = string.Empty;

    /// <summary>
    /// JavaScript runtime(s) for yt-dlp to use (e.g. "nodejs", "deno").
    /// Maps to yt-dlp's --js-runtimes flag. Leave empty to use the default.
    /// </summary>
    public string JsRuntimes { get; set; } = string.Empty;
}
