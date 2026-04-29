using Application.Common.Abstractions;
using Spectre.Console;

namespace DJHelper.UI;

internal sealed class SpectreProgressReporter : IProgressReporter
{
    public void ReportPlaylistStart(string name, int trackCount)
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[bold yellow]Downloading playlist:[/] [white]{Markup.Escape(name)}[/] [grey]({trackCount} tracks)[/]");
        AnsiConsole.WriteLine();
    }

    public void ReportTrackResult(int index, int total, string trackLabel, bool success, string? error)
    {
        var indexTag = $"[grey][[{index}/{total}]][/]";

        if (success)
            AnsiConsole.MarkupLine($"{indexTag} [green]✓[/] {Markup.Escape(trackLabel)}");
        else
            AnsiConsole.MarkupLine($"{indexTag} [red]✗[/] {Markup.Escape(trackLabel)} [grey]— {Markup.Escape(error ?? "unknown error")}[/]");
    }

    public void ReportPlaylistComplete(int succeeded, int failed)
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[bold]Completed:[/] [green]{succeeded} succeeded[/], [red]{failed} failed[/]");
        AnsiConsole.WriteLine();
    }
}
