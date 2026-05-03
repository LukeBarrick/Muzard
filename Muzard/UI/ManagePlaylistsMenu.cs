using Application.Common.Abstractions;
using Application.Playlists.Commands.RemoveTrackedPlaylists;
using Application.Playlists.Commands.SavePlaylists;
using MediatR;
using Spectre.Console;

namespace DJHelper.UI;

internal sealed class ManagePlaylistsMenu
{
    private readonly IMediator _mediator;
    private readonly IPlaylistConfigRepository _configRepository;

    public ManagePlaylistsMenu(IMediator mediator, IPlaylistConfigRepository configRepository)
    {
        _mediator = mediator;
        _configRepository = configRepository;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        const string addLabel    = "Add Playlists";
        const string removeLabel = "Remove Playlists";
        const string backLabel   = "Back";

        while (!cancellationToken.IsCancellationRequested)
        {
            AnsiConsole.WriteLine();
            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold]Manage Playlists[/]")
                    .AddChoices(addLabel, removeLabel, backLabel));

            if (choice == backLabel)
                break;

            if (choice == addLabel)
                await RunAddAsync(cancellationToken);
            else
                await RunRemoveAsync(cancellationToken);
        }
    }

    private async Task RunAddAsync(CancellationToken cancellationToken)
    {
        AnsiConsole.WriteLine();
        var platform = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Select platform:[/]")
                .AddChoices("Spotify", "SoundCloud"));

        AnsiConsole.WriteLine();
        var input = AnsiConsole.Ask<string>("[yellow]Enter playlist names[/] [grey](comma-separated):[/]");

        var names = input
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            AnsiConsole.MarkupLine("[red]No playlist names entered.[/]");
            return;
        }

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[grey]Searching Spotify for {names.Count} playlist(s)…[/]");

        var result = await _mediator.Send(new SavePlaylistsCommand(names, platform), cancellationToken);

        AnsiConsole.WriteLine();

        if (result.IsSuccess)
        {
            AnsiConsole.MarkupLine($"[green]✓ {names.Count} playlist(s) saved successfully.[/]");
        }
        else if (result.Errors.Count > 0)
        {
            var savedCount = names.Count - result.Errors.Count;
            if (savedCount > 0)
                AnsiConsole.MarkupLine($"[green]✓ {savedCount} playlist(s) saved.[/]");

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

    private async Task RunRemoveAsync(CancellationToken cancellationToken)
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
            AnsiConsole.MarkupLine("[yellow]No playlists tracked yet. Use 'Add Playlists' first.[/]");
            AnsiConsole.WriteLine();
            return;
        }

        var selected = AnsiConsole.Prompt(
            new MultiSelectionPrompt<string>()
                .Title("[yellow]Select playlists to remove:[/]")
                .Required()
                .PageSize(15)
                .InstructionsText("[grey](Press [blue]<space>[/] to toggle, [green]<enter>[/] to confirm)[/]")
                .AddChoices(config.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order()));

        AnsiConsole.WriteLine();

        var result = await _mediator.Send(new RemoveTrackedPlaylistsCommand(selected), cancellationToken);

        AnsiConsole.WriteLine();

        if (result.IsSuccess)
        {
            AnsiConsole.MarkupLine($"[green]✓ {selected.Count} playlist(s) removed.[/]");
        }
        else if (result.Errors.Count > 0)
        {
            var removedCount = selected.Count - result.Errors.Count;
            if (removedCount > 0)
                AnsiConsole.MarkupLine($"[green]✓ {removedCount} playlist(s) removed.[/]");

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
