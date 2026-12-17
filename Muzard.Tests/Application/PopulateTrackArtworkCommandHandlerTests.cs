using Application.Common.Abstractions;
using Application.Playlists.Commands.PopulateTrackArtwork;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using Moq;
using NUnit.Framework;

namespace Muzard.Tests.Application;

[TestFixture]
public class PopulateTrackArtworkCommandHandlerTests
{
    private static readonly ArtworkImage Image = new([1, 2, 3], "image/jpeg");

    private Mock<IArtworkProviderResolver> _resolver = null!;
    private Mock<IArtworkProvider> _provider = null!;
    private Mock<ITrackArtworkTagService> _tagService = null!;
    private Mock<IProgressReporter> _reporter = null!;
    private PopulateTrackArtworkCommandHandler _handler = null!;
    private string _filePath = null!;

    [SetUp]
    public void SetUp()
    {
        _filePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp3");
        File.WriteAllBytes(_filePath, []);

        _provider = new Mock<IArtworkProvider>();
        _resolver = new Mock<IArtworkProviderResolver>();
        _resolver.Setup(r => r.ResolveByPlatform(It.IsAny<string>()))
            .Returns(Result.Success(_provider.Object));

        _tagService = new Mock<ITrackArtworkTagService>();
        _tagService.Setup(t => t.HasArtwork(_filePath)).Returns(Result.Success(false));
        _tagService.Setup(t => t.EmbedArtwork(_filePath, Image)).Returns(Result.Success());

        _reporter = new Mock<IProgressReporter>();
        _handler = new PopulateTrackArtworkCommandHandler(_resolver.Object, _tagService.Object, _reporter.Object);
    }

    [TearDown]
    public void TearDown() => File.Delete(_filePath);

    [TestCase("Spotify", "4uLU6hMCjMI75M1A2tKUQC")]
    [TestCase("SoundCloud", "soundcloud:tracks:123456")]
    public async Task Handle_TrackWithoutArtwork_FetchesByIdAndEmbeds(string platform, string trackId)
    {
        _provider.Setup(p => p.GetArtworkAsync(trackId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Image));

        var result = await _handler.Handle(
            new PopulateTrackArtworkCommand(platform, trackId, _filePath), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _resolver.Verify(r => r.ResolveByPlatform(platform), Times.Once);
        _tagService.Verify(t => t.EmbedArtwork(_filePath, Image), Times.Once);
        _reporter.Verify(r => r.ReportArtworkResult(Path.GetFileNameWithoutExtension(_filePath), true, null), Times.Once);
    }

    [Test]
    public async Task Handle_TrackAlreadyHasArtwork_DoesNothing()
    {
        _tagService.Setup(t => t.HasArtwork(_filePath)).Returns(Result.Success(true));

        var result = await _handler.Handle(
            new PopulateTrackArtworkCommand("Spotify", "id", _filePath), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _provider.Verify(p => p.GetArtworkAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _tagService.Verify(t => t.EmbedArtwork(It.IsAny<string>(), It.IsAny<ArtworkImage>()), Times.Never);
    }

    [Test]
    public async Task Handle_FileMissing_ReturnsFileNotFound()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.mp3");

        var result = await _handler.Handle(
            new PopulateTrackArtworkCommand("Spotify", "id", missing), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Code, Is.EqualTo(ArtworkErrors.FileNotFound(missing).Code));
    }

    [Test]
    public async Task Handle_UnknownPlatform_ReturnsResolverError()
    {
        var error = new Error("Artwork.UnknownPlatform", "unknown");
        _resolver.Setup(r => r.ResolveByPlatform("Deezer")).Returns(Result.Failure<IArtworkProvider>(error));

        var result = await _handler.Handle(
            new PopulateTrackArtworkCommand("Deezer", "id", _filePath), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(error));
        _reporter.Verify(r => r.ReportArtworkResult(It.IsAny<string>(), false, error.Message), Times.Once);
    }

    [Test]
    public async Task Handle_ProviderFails_DoesNotEmbed()
    {
        _provider.Setup(p => p.GetArtworkAsync("id", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ArtworkImage>(ArtworkErrors.NotAvailable));

        var result = await _handler.Handle(
            new PopulateTrackArtworkCommand("Spotify", "id", _filePath), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(ArtworkErrors.NotAvailable));
        _tagService.Verify(t => t.EmbedArtwork(It.IsAny<string>(), It.IsAny<ArtworkImage>()), Times.Never);
    }

    [Test]
    public async Task Handle_EmbedFails_ReturnsEmbedError()
    {
        var error = ArtworkErrors.EmbedFailed(_filePath, "boom");
        _provider.Setup(p => p.GetArtworkAsync("id", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Image));
        _tagService.Setup(t => t.EmbedArtwork(_filePath, Image)).Returns(Result.Failure(error));

        var result = await _handler.Handle(
            new PopulateTrackArtworkCommand("Spotify", "id", _filePath), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(error));
    }
}
