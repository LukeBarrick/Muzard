using Application.Common.Abstractions;
using Application.Playlists.Commands.SyncLibrary;
using MediatR;
using Spectre.Console;

namespace DJHelper.UI;

internal sealed class SyncLibraryMenu
{
    private readonly IMediator _mediator;
    private readonly IPlaylistConfigRepository _configRepository;

    private readonly ISettingsRepository _settingsRepository;

    public SyncLibraryMenu(
        IMediator mediator,
        IPlaylistConfigRepository configRepository,
        ISettingsRepository settingsRepository)
    {
        _mediator = mediator;
        _configRepository = configRepository;
        _settingsRepository = settingsRepository;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        AnsiConsole.WriteLine();

        var configResult = await _configRepository.GetAllAsync(cancellationToken);
        if (configResult.IsFailure)
        {
            AnsiConsole.MarkupLine($"[red]✗ Failed to load saved playlists: {Markup.Escape(configResult.Error.Message)}[/]");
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
        var baseDir = await ResolveBaseDirectoryAsync(cancellationToken);
        if (baseDir is null)
            return;
        AnsiConsole.WriteLine();

        var result = await _mediator.Send(new SyncLibraryCommand(baseDir, selected), cancellationToken);

        if (result.IsSuccess)
        {
            AnsiConsole.MarkupLine($"[green]✓ Sync complete for {selected.Count} playlist(s).[/]");
        }
        else if (result.Errors.Count > 0)
        {
            AnsiConsole.MarkupLine($"[yellow]Sync finished with {result.Errors.Count} error(s):[/]");
            var panel = new Panel(string.Join("\n", result.Errors.Select(e => $"[red]• {Markup.Escape(e.Message)}[/]")))
            {
                Header = new PanelHeader("[red] Errors [/]"),
                Border = BoxBorder.Rounded
            };
            AnsiConsole.Write(panel);
        }
        else
        {
            AnsiConsole.MarkupLine($"[red]✗ {Markup.Escape(result.Error.Message)}[/]");
        }

        AnsiConsole.WriteLine();
    }

    private async Task<string?> ResolveBaseDirectoryAsync(CancellationToken cancellationToken)
    {
        var defaultResult = await _settingsRepository.GetDefaultDirectoryAsync(cancellationToken);
        if (defaultResult.IsFailure)
        {
            AnsiConsole.MarkupLine($"[red]✗ {Markup.Escape(defaultResult.Error.Message)}[/]");
            return null;
        }

        if (!string.IsNullOrWhiteSpace(defaultResult.Value))
        {
            AnsiConsole.MarkupLine($"[grey]Using default directory: {Markup.Escape(defaultResult.Value)}[/]");
            return defaultResult.Value;
        }

        var baseDir = AnsiConsole.Ask<string>("[yellow]Enter base directory for sync:[/]");

        if (AnsiConsole.Confirm("[yellow]Save this as the default directory?[/]", defaultValue: false))
        {
            var saveResult = await _settingsRepository.SetDefaultDirectoryAsync(baseDir, cancellationToken);
            if (saveResult.IsFailure)
                AnsiConsole.MarkupLine($"[red]✗ {Markup.Escape(saveResult.Error.Message)}[/]");
            else
                AnsiConsole.MarkupLine("[green]✓ Default directory saved.[/]");
        }

        return baseDir;
    }
}
