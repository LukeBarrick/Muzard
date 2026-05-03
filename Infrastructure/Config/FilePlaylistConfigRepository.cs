using System.Text.Json;
using Application.Common.Abstractions;
using Domain.Common.Abstractions;

namespace Infrastructure.Config;

internal sealed record SaveEntry(string Name, string Url);

internal sealed class FilePlaylistConfigRepository : IPlaylistConfigRepository
{
    private readonly string _configPath;

    public FilePlaylistConfigRepository()
    {
        _configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".djhelper", "playlists.json");
    }

    public async Task<Result<IReadOnlyList<PlaylistConfigEntry>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(_configPath))
                return Result.Success<IReadOnlyList<PlaylistConfigEntry>>([]);

            var json = await File.ReadAllTextAsync(_configPath, cancellationToken);

            List<SaveEntry>? entries;
            try
            {
                entries = JsonSerializer.Deserialize<List<SaveEntry>>(json);
            }
            catch (JsonException)
            {
                // Old dict format or corrupt file — return empty so the user re-saves
                return Result.Success<IReadOnlyList<PlaylistConfigEntry>>([]);
            }

            IReadOnlyList<PlaylistConfigEntry> result = entries is not null
                ? entries.Select(e => new PlaylistConfigEntry(e.Name, e.Url)).ToList()
                : [];

            return Result.Success(result);
        }
        catch (Exception ex)
        {
            return Result.Failure<IReadOnlyList<PlaylistConfigEntry>>(
                new Domain.Abstractions.Error("Config.ReadFailed", $"Failed to read playlist config: {ex.Message}"));
        }
    }

    public async Task<Result> SaveAsync(IReadOnlyList<PlaylistConfigEntry> entries, CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
            var saveEntries = entries.Select(e => new SaveEntry(e.Name, e.Url)).ToList();
            var json = JsonSerializer.Serialize(saveEntries, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_configPath, json, cancellationToken);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(
                new Domain.Abstractions.Error("Config.WriteFailed", $"Failed to write playlist config: {ex.Message}"));
        }
    }
}
