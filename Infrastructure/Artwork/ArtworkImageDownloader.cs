using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;

namespace Infrastructure.Artwork;

internal static class ArtworkImageDownloader
{
    public static async Task<Result<ArtworkImage>> DownloadAsync(
        IHttpClientFactory httpClientFactory, string imageUrl, CancellationToken cancellationToken)
    {
        try
        {
            // Image CDNs must not receive the platform API credentials
            var client = httpClientFactory.CreateClient();
            using var response = await client.GetAsync(imageUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return Result.Failure<ArtworkImage>(
                    ArtworkErrors.FetchFailed($"Image host returned {(int)response.StatusCode}."));

            var data = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (data.Length == 0)
                return Result.Failure<ArtworkImage>(ArtworkErrors.NotAvailable);

            var mimeType = response.Content.Headers.ContentType?.MediaType;
            if (string.IsNullOrWhiteSpace(mimeType) || !mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                mimeType = "image/jpeg";

            return Result.Success(new ArtworkImage(data, mimeType));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result.Failure<ArtworkImage>(ArtworkErrors.FetchFailed(ex.Message));
        }
    }
}
