using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using TagLib;

namespace Infrastructure.Artwork;

internal sealed class TagLibTrackArtworkTagService : ITrackArtworkTagService
{
    static TagLibTrackArtworkTagService()
    {
        // Windows Media Player and Explorer don't reliably read ID3v2.4 cover art; v2.3 is universally supported
        TagLib.Id3v2.Tag.DefaultVersion = 3;
        TagLib.Id3v2.Tag.ForceDefaultVersion = true;
    }

    public Result<bool> HasArtwork(string filePath)
    {
        try
        {
            using var file = TagLib.File.Create(filePath);
            if (file.Tag.Pictures.Length == 0)
                return Result.Success(false);

            // Art stored in an ID3v2.4 tag is invisible to Windows players, so treat it as missing and rewrite as v2.3
            var id3v2 = file.GetTag(TagTypes.Id3v2) as TagLib.Id3v2.Tag;
            return Result.Success(id3v2 is null || id3v2.Version == 3);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(ArtworkErrors.ReadTagsFailed(filePath, ex.Message));
        }
    }

    public Result EmbedArtwork(string filePath, ArtworkImage image)
    {
        try
        {
            using var file = TagLib.File.Create(filePath);
            file.Tag.Pictures =
            [
                new Picture(new ByteVector(image.Data))
                {
                    Type = PictureType.FrontCover,
                    MimeType = image.MimeType
                }
            ];
            file.Save();
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(ArtworkErrors.EmbedFailed(filePath, ex.Message));
        }
    }
}
