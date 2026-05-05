using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Domain.Entities;
using Domain.Services;
using Domain.ValueObjects;
using Infrastructure.Options;
using Microsoft.Extensions.Options;
using YoutubeDLSharp;
using YoutubeDLSharp.Options;

namespace Infrastructure.YtDlp;

internal sealed class YtDlpTrackDownloadService : ITrackDownloadService
{
    private readonly YtDlpOptions _options;

    public string SupportedPlatform => "Spotify";
    public YtDlpTrackDownloadService(IOptions<YtDlpOptions> options)
    {
        _options = options.Value;
    }

    public async Task<Result> DownloadAsync(Track track, DownloadPath path, CancellationToken cancellationToken = default)
    {
        var filePath = path.Value + '/' + track.SafeFileName + ".mp3";

        if (File.Exists(filePath))
            return ApplicationError.FileAlreadyExists(path.Value);

        var ytdl = new YoutubeDL();

        if (!string.IsNullOrWhiteSpace(_options.BinaryPath))
            ytdl.YoutubeDLPath = _options.BinaryPath;

        if (!string.IsNullOrWhiteSpace(_options.FfmpegPath))
            ytdl.FFmpegPath = _options.FfmpegPath;

        ytdl.OutputFolder = path.Value;
        ytdl.OutputFileTemplate = $"{track.SafeFileName}.%(ext)s";

        // RunAudioDownload already sets -x / --audio-format / --audio-quality.
        // Only inject options it doesn't manage itself; overrideOptions replaces
        // the built-in flags entirely so we keep this minimal.
        var optionSet = new OptionSet
        {
            IgnoreErrors = false,
            NoPlaylist = true,
            AudioQuality = 0, // best quality (VBR 0)
            FfmpegLocation = !string.IsNullOrWhiteSpace(_options.FfmpegPath) ? _options.FfmpegPath : null,
            CookiesFromBrowser = !string.IsNullOrWhiteSpace(_options.CookiesFromBrowser) ? _options.CookiesFromBrowser : null,
            Cookies = !string.IsNullOrWhiteSpace(_options.CookiesFile) ? _options.CookiesFile : null,
            JsRuntimes = !string.IsNullOrWhiteSpace(_options.JsRuntimes) ? _options.JsRuntimes : null
        };

        // Search YouTube for the track using yt-dlp's ytsearch feature
        var searchUrl = $"ytsearch1:{track.SearchQuery}";

        try
        {
            var result = await ytdl.RunAudioDownload(
                searchUrl,
                AudioConversionFormat.Mp3,
                cancellationToken,
                overrideOptions: optionSet);

            if (result.Success)
                return Result.Success();

            var errorMessage = result.ErrorOutput.Length > 0
                ? string.Join(" ", result.ErrorOutput)
                : "Unknown error";

            if (errorMessage.Contains("No video results", StringComparison.OrdinalIgnoreCase) ||
                errorMessage.Contains("did not match", StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure(DownloadErrors.TrackNotFound);
            }

            return Result.Failure(
                new Error(DownloadErrors.DownloadFailed.Code, $"{DownloadErrors.DownloadFailed.Message} {errorMessage}"));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex.Message.Contains("yt-dlp", StringComparison.OrdinalIgnoreCase)
                                   || ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(DownloadErrors.BinaryNotFound);
        }
        catch (Exception ex)
        {
            return Result.Failure(
                new Error(DownloadErrors.DownloadFailed.Code, $"{DownloadErrors.DownloadFailed.Message} {ex.Message}"));
        }
    }
}
