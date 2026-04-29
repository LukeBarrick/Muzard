using Domain.Abstractions;
using Domain.Common.Abstractions;

namespace Domain.ValueObjects;

public sealed class DownloadPath
{
    public string Value { get; }

    private DownloadPath(string value) => Value = value;

    public static Result<DownloadPath> Create(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return Result.Failure<DownloadPath>(DownloadErrors.InvalidPath);

        try
        {
            var fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(fullPath);
            return Result.Success(new DownloadPath(fullPath));
        }
        catch (Exception)
        {
            return Result.Failure<DownloadPath>(DownloadErrors.InvalidPath);
        }
    }
}
