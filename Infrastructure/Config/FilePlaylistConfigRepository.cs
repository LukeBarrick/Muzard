using System.Text.Json;
using Application.Common.Abstractions;
using Domain.Common.Abstractions;

namespace Infrastructure.Config;

internal sealed class FilePlaylistConfigRepository : IPlaylistConfigRepository
{
    private readonly string _configPath;

    public FilePlaylistConfigRepository()
    {
        _configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".djhelper", "playlists.json");
    }

    public async Task<Result<Dictionary<string, string>>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(_configPath))
                return Result.Success(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

            var json = await File.ReadAllTextAsync(_configPath, cancellationToken);
            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            return Result.Success(
                data is not null
                    ? new Dictionary<string, string>(data, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            return Result.Failure<Dictionary<string, string>>(
                new Domain.Abstractions.Error("Config.ReadFailed", $"Failed to read playlist config: {ex.Message}"));
        }
    }

    public async Task<Result> SaveAsync(Dictionary<string, string> nameToUrl, CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
            var json = JsonSerializer.Serialize(nameToUrl, new JsonSerializerOptions { WriteIndented = true });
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
