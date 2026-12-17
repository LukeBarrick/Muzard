using Spectre.Console;

namespace DJHelper.UI;

internal sealed class MainMenu
{
    private readonly ManagePlaylistsMenu _managePlaylistsMenu;
    private readonly SyncLibraryMenu _syncLibraryMenu;
    private readonly SettingsMenu _settingsMenu;

    // Options list — add new entries here to extend the menu
    private readonly List<(string Label, Func<CancellationToken, Task> Handler)> _options;

    public MainMenu(ManagePlaylistsMenu managePlaylistsMenu, SyncLibraryMenu syncLibraryMenu, SettingsMenu settingsMenu)
    {
        _managePlaylistsMenu = managePlaylistsMenu;
        _syncLibraryMenu = syncLibraryMenu;
        _settingsMenu = settingsMenu;

        _options =
        [
            ("Manage Playlists", ct => _managePlaylistsMenu.RunAsync(ct)),
            ("Sync Library",     ct => _syncLibraryMenu.RunAsync(ct)),
            ("Settings",         ct => _settingsMenu.RunAsync(ct)),
        ];
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        AnsiConsole.Write(
            new FigletText("Muzard!")
                .Centered()
                .Color(Color.MediumPurple));

        AnsiConsole.MarkupLine("[grey]Manage your music library — powered by Spotify & yt-dlp[/]");
        AnsiConsole.WriteLine();

        const string exitLabel = "Exit";
        var choices = _options.Select(o => o.Label).Append(exitLabel).ToList();

        while (!cancellationToken.IsCancellationRequested)
        {
            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold]What would you like to do?[/]")
                    .PageSize(10)
                    .AddChoices(choices));

            if (choice == exitLabel)
                break;

            var handler = _options.First(o => o.Label == choice).Handler;

            // Ctrl+C cancels only the running operation; the menu stays usable afterwards
            using var operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            ConsoleCancelEventHandler onCancel = (_, e) =>
            {
                e.Cancel = true;
                operationCts.Cancel();
            };

            Console.CancelKeyPress += onCancel;
            try
            {
                await handler(operationCts.Token);
            }
            catch (OperationCanceledException)
            {
                AnsiConsole.MarkupLine("[yellow]Operation cancelled.[/]");
            }
            finally
            {
                Console.CancelKeyPress -= onCancel;
            }
        }
    }
}
