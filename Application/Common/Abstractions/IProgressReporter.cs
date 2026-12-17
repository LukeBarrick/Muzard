namespace Application.Common.Abstractions;

public interface IProgressReporter
{
    void ReportPlaylistStart(string name, int trackCount);
    void ReportTrackResult(int index, int total, string trackLabel, bool success, string? error);
    void ReportPlaylistComplete(int succeeded, int failed);
    void ReportArtworkResult(string trackLabel, bool success, string? error);
}
