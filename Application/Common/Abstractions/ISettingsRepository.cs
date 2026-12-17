using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

public interface ISettingsRepository
{
    Task<Result<string?>> GetDefaultDirectoryAsync(CancellationToken cancellationToken = default);

    /// <summary>Persists the default directory (normalised to a full path). Pass null to clear it.</summary>
    Task<Result<string?>> SetDefaultDirectoryAsync(string? path, CancellationToken cancellationToken = default);
}
