using Application.Common.Abstractions;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.PopulateTrackArtwork;

internal sealed class PopulateTrackArtworkCommandHandler : IRequestHandler<PopulateTrackArtworkCommand, Result>
{
    private readonly IArtworkProviderResolver _providerResolver;
    private readonly ITrackArtworkTagService _tagService;
    private readonly IProgressReporter _progressReporter;

    public PopulateTrackArtworkCommandHandler(
        IArtworkProviderResolver providerResolver,
        ITrackArtworkTagService tagService,
        IProgressReporter progressReporter)
    {
        _providerResolver = providerResolver;
        _tagService = tagService;
        _progressReporter = progressReporter;
    }

    public async Task<Result> Handle(PopulateTrackArtworkCommand request, CancellationToken cancellationToken)
    {
        if (!File.Exists(request.FilePath))
            return Result.Failure(ArtworkErrors.FileNotFound(request.FilePath));

        var hasArtworkResult = _tagService.HasArtwork(request.FilePath);
        if (hasArtworkResult.IsFailure)
            return Result.Failure(hasArtworkResult.Error);

        if (hasArtworkResult.Value)
            return Result.Success();

        var result = await FetchAndEmbedAsync(request, cancellationToken);

        _progressReporter.ReportArtworkResult(
            Path.GetFileNameWithoutExtension(request.FilePath),
            result.IsSuccess,
            result.IsSuccess ? null : result.Error.Message);

        return result;
    }

    private async Task<Result> FetchAndEmbedAsync(PopulateTrackArtworkCommand request, CancellationToken cancellationToken)
    {
        var providerResult = _providerResolver.ResolveByPlatform(request.Platform);
        if (providerResult.IsFailure)
            return Result.Failure(providerResult.Error);

        var artworkResult = await providerResult.Value.GetArtworkAsync(request.TrackId, cancellationToken);
        if (artworkResult.IsFailure)
            return Result.Failure(artworkResult.Error);

        return _tagService.EmbedArtwork(request.FilePath, artworkResult.Value);
    }
}
