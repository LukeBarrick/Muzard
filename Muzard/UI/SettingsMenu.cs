using Application.Common.Abstractions;
using Spectre.Console;

namespace DJHelper.UI;

internal sealed class SettingsMenu
{
    private readonly ISettingsRepository _settingsRepository;

    public SettingsMenu(ISettingsRepository settingsRepository)
    {
        _settingsRepository = settingsRepository;
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        const string setLabel   = "Set default directory";
        const string clearLabel = "Clear default directory";
        const string backLabel  = "Back";

        while (!cancellationToken.IsCancellationRequested)
        {
            AnsiConsole.WriteLine();

            var current = await _settingsRepository.GetDefaultDirectoryAsync(cancellationToken);
            if (current.IsFailure)
            {
                AnsiConsole.MarkupLine($"[red]✗ {Markup.Escape(current.Error.Message)}[/]");
                return;
            }

            var currentLabel = string.IsNullOrWhiteSpace(current.Value)
                ? "[grey]not set[/]"
                : $"[green]{Markup.Escape(current.Value)}[/]";

            var choices = string.IsNullOrWhiteSpace(current.Value)
                ? new[] { setLabel, backLabel }
                : [setLabel, clearLabel, backLabel];

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title($"[bold]Settings[/] — default directory: {currentLabel}")
                    .AddChoices(choices));

            if (choice == backLabel)
                break;

            if (choice == setLabel)
            {
                var path = AnsiConsole.Ask<string>("[yellow]Enter default directory:[/]");
                await SaveAsync(path, cancellationToken);
            }
            else
            {
                await SaveAsync(null, cancellationToken);
            }
        }
    }

    private async Task SaveAsync(string? path, CancellationToken cancellationToken)
    {
        var result = await _settingsRepository.SetDefaultDirectoryAsync(path, cancellationToken);
        if (result.IsFailure)
            AnsiConsole.MarkupLine($"[red]✗ {Markup.Escape(result.Error.Message)}[/]");
        else if (result.Value is null)
            AnsiConsole.MarkupLine("[green]✓ Default directory cleared.[/]");
        else
            AnsiConsole.MarkupLine($"[green]✓ Default directory set to {Markup.Escape(result.Value)}[/]");
    }
}
