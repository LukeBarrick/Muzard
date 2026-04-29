namespace Domain.Entities;

public sealed class Track
{
    public string Id { get; }
    public string Title { get; }
    public string Artist { get; }
    public TimeSpan Duration { get; }

    private Track(string id, string title, string artist, TimeSpan duration)
    {
        Id = id;
        Title = title;
        Artist = artist;
        Duration = duration;
    }

    public static Track Create(string id, string title, string artist, TimeSpan duration)
        => new(id, title, artist, duration);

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
