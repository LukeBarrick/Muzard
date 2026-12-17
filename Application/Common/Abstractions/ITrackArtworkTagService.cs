using Domain.Common.Abstractions;

namespace Application.Common.Abstractions;

/// <summary>Reads and writes embedded cover art on local audio files.</summary>
public interface ITrackArtworkTagService
{
    Result<bool> HasArtwork(string filePath);

    Result EmbedArtwork(string filePath, ArtworkImage image);
}
