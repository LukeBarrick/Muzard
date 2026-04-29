using Domain.Common.Abstractions;

namespace Domain.Abstractions;

public static class DownloadErrors
{
    public static readonly Error InvalidPath = new("Download.InvalidPath", "The output folder path is invalid or cannot be created.");
    public static readonly Error TrackNotFound = new("Download.TrackNotFound", "No matching track could be found on YouTube.");
    public static readonly Error DownloadFailed = new("Download.DownloadFailed", "The download failed. yt-dlp reported an error.");
    public static readonly Error BinaryNotFound = new("Download.BinaryNotFound", "The yt-dlp binary could not be found. Ensure it is installed and available on PATH.");
}
