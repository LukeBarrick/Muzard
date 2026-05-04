namespace Domain.Entities;

public sealed class Track
{
    public string Id { get; }
    public string Title { get; }
    public string Artist { get; }
    public TimeSpan Duration { get; }
    public string? SourceUrl { get; }

    private Track(string id, string title, string artist, TimeSpan duration, string? sourceUrl)
    {
        Id = id;
        Title = title;
        Artist = artist;
        Duration = duration;
        SourceUrl = sourceUrl;
    }

    public static Track Create(string id, string title, string artist, TimeSpan duration, string? sourceUrl = null)
        => new(id, title, artist, duration, sourceUrl);

    public string SearchQuery => $"{Artist} - {Title}";
    public string SafeFileName => $"{Artist} - {Title}"
        .Replace(":", "")
        .Replace("/", "")
        .Replace("\\", "")
        .Replace("*", "")
        .Replace("?", "")
        .Replace("\"", "")
        .Replace("<", "")
        .Replace(">", "")
        .Replace("|", "");
}
