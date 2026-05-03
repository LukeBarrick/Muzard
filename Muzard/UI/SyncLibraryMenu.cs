using Application.Common.Abstractions;
using Application.Playlists.Commands.SyncLibrary;
using MediatR;
using Spectre.Console;

namespace DJHelper.UI;

internal sealed class SyncLibraryMenu
{
    private readonly IMediator _mediator;
    private readonly IPlaylistConfigRepository _configRepository;

    public SyncLibraryMenu(IMediator mediator, IPlaylistConfigRepository configRepository)
    {
        _mediator = mediator;
        _configRepository = configRepository;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        AnsiConsole.WriteLine();

        var configResult = await _configRepository.GetAllAsync(cancellationToken);
        if (configResult.IsFailure)
        {
            AnsiConsole.MarkupLine($"[red]✗ Failed to load saved playlists: {Markup.Escape(configResult.Error.message)}[/]");
            return;
        }

        var config = configResult.Value;
        if (config.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No playlists saved yet. Use 'Save Playlists' first.[/]");
            AnsiConsole.WriteLine();
            return;
        }

        var selected = AnsiConsole.Prompt(
            new MultiSelectionPrompt<string>()
                .Title("[yellow]Select playlists to sync:[/]")
                .Required()
                .PageSize(15)
                .InstructionsText("[grey](Press [blue]<space>[/] to toggle, [green]<enter>[/] to confirm)[/]")
                .AddChoices(config.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order()));

        AnsiConsole.WriteLine();
        var baseDir = AnsiConsole.Ask<string>("[yellow]Enter base directory for sync:[/]");
        AnsiConsole.WriteLine();

        var result = await _mediator.Send(new SyncLibraryCommand(baseDir, selected), cancellationToken);

        if (result.IsSuccess)
        {
            AnsiConsole.MarkupLine($"[green]✓ Sync complete for {selected.Count} playlist(s).[/]");
        }
        else if (result.Errors.Count > 0)
        {
            AnsiConsole.MarkupLine($"[yellow]Sync finished with {result.Errors.Count} error(s):[/]");
            var panel = new Panel(string.Join("\n", result.Errors.Select(e => $"[red]• {Markup.Escape(e.message)}[/]")))
            {
                Header = new PanelHeader("[red] Errors [/]"),
                Border = BoxBorder.Rounded
            };
            AnsiConsole.Write(panel);
        }
        else
        {
            AnsiConsole.MarkupLine($"[red]✗ {Markup.Escape(result.Error.message)}[/]");
        }

        AnsiConsole.WriteLine();
    }
}
