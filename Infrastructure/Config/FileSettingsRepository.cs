using System.Text.Json;
using Application.Common.Abstractions;
using Domain.Common.Abstractions;
using Domain.ValueObjects;

namespace Infrastructure.Config;

internal sealed record SettingsEntry(string? DefaultDirectory);

internal sealed class FileSettingsRepository : ISettingsRepository
{
    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".djhelper", "settings.json");

    public async Task<Result<string?>> GetDefaultDirectoryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return Result.Success(await ReadAsync(cancellationToken) is { } s ? s.DefaultDirectory : null);
        }
        catch (Exception ex)
        {
            return Result.Failure<string?>(
                new Error("Settings.ReadFailed", $"Failed to read settings: {ex.Message}"));
        }
    }

    public async Task<Result<string?>> SetDefaultDirectoryAsync(string? path, CancellationToken cancellationToken = default)
    {
        string? normalised = null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            var downloadPath = DownloadPath.Create(path);
            if (downloadPath.IsFailure)
                return Result.Failure<string?>(downloadPath.Error);
            normalised = downloadPath.Value.Value;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            var json = JsonSerializer.Serialize(
                new SettingsEntry(normalised), new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_settingsPath, json, cancellationToken);
            return Result.Success(normalised);
        }
        catch (Exception ex)
        {
            return Result.Failure<string?>(
                new Error("Settings.WriteFailed", $"Failed to write settings: {ex.Message}"));
        }
    }

    private async Task<SettingsEntry?> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_settingsPath))
            return null;

        var json = await File.ReadAllTextAsync(_settingsPath, cancellationToken);
        try
        {
            return JsonSerializer.Deserialize<SettingsEntry>(json);
        }
        catch (JsonException)
        {
            // Corrupt file — treat as no settings
            return null;
        }
    }
}
