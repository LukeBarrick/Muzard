namespace Domain.Entities;

public sealed class Playlist
{
    private readonly List<Track> _tracks;

    public string Id { get; }
    public string Name { get; }
    public IReadOnlyList<Track> Tracks => _tracks.AsReadOnly();

    private Playlist(string id, string name, List<Track> tracks)
    {
        Id = id;
        Name = name;
        _tracks = tracks;
    }

    public static Playlist Create(string id, string name, IEnumerable<Track> tracks)
        => new(id, name, tracks.ToList());
}
