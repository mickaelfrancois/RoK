using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto.MusicDataApi;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Features.Artists.Services;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;

namespace Rok.ApplicationTests.Features.Artists.Services;

public class ArtistApiServiceTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IMusicDataApiService> _musicData = new();
    private readonly Mock<IArtistPictureService> _pictureService = new();
    private readonly Mock<IBackdropPicture> _backdropPicture = new();

    private ArtistApiService BuildService() => new(_mediator, _musicData.Object, NullLogger<ArtistApiService>.Instance);

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should return None when artist name is empty")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReturnNone_WhenNameMissing()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "" };
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Equal(ArtistApiUpdateResult.None, result);
        _musicData.Verify(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should return None when API retry is not allowed")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReturnNone_WhenRetryNotAllowed()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(false);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Equal(ArtistApiUpdateResult.None, result);
        _musicData.Verify(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact(DisplayName = "a_transient_api_failure_does_not_record_the_artist_last_attempt")]
    public async Task TransientApiFailure_DoesNotRecordTheArtistLastAttempt()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(((MusicDataArtistDto?)null, false));
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Equal(ArtistApiUpdateResult.None, result);
        Assert.Empty(_mediator.Sent<UpdateArtistGetMetaDataLastAttemptRequest>());
        Assert.Null(artist.GetMetaDataLastAttempt);
    }

    [Fact(DisplayName = "a_definitive_not_found_answer_records_the_artist_last_attempt")]
    public async Task DefinitiveNotFoundAnswer_RecordsTheArtistLastAttempt()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(((MusicDataArtistDto?)null, true));
        ArtistApiService sut = BuildService();

        // Act
        await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistGetMetaDataLastAttemptRequest sent = Assert.Single(_mediator.Sent<UpdateArtistGetMetaDataLastAttemptRequest>());
        Assert.Equal(1, sent.ArtistId);
        Assert.NotNull(artist.GetMetaDataLastAttempt);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should return None when the API returns null")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReturnNone_WhenApiReturnsNull()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(((MusicDataArtistDto?)null, true));
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Equal(ArtistApiUpdateResult.None, result);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should return None when the API response has no MusicBrainz id")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReturnNone_WhenApiResponseHasNoMbid()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()))
                  .ReturnsAsync((new MusicDataArtistDto { MusicBrainzID = string.Empty }, true));
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Equal(ArtistApiUpdateResult.None, result);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should report PictureDownloaded when the picture is fetched and now exists")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReportPictureDownloaded_WhenPictureFetched()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", PictureUrl = "https://example.com/pic.jpg" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.SetupSequence(p => p.PictureExists(artist.Name)).Returns(false).Returns(true);
        _pictureService.Setup(p => p.GetPictureFilePath(artist.Name)).Returns("C:/tmp/Beatles.jpg");
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.True(result.PictureDownloaded);
        Assert.False(result.BackdropsDownloaded);
        _musicData.Verify(m => m.DownloadArtistPictureAsync(artistApi, "C:/tmp/Beatles.jpg", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should not report PictureDownloaded when the picture already exists locally")]
    public async Task GetAndUpdateArtistDataAsync_ShouldNotReportPictureDownloaded_WhenPictureAlreadyExists()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", PictureUrl = "https://example.com/pic.jpg" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.False(result.PictureDownloaded);
        _musicData.Verify(m => m.DownloadArtistPictureAsync(It.IsAny<MusicDataArtistDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should not report PictureDownloaded when the API picture URL is empty")]
    public async Task GetAndUpdateArtistDataAsync_ShouldNotReportPictureDownloaded_WhenApiPictureUrlIsEmpty()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", PictureUrl = string.Empty };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(false);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.False(result.PictureDownloaded);
        _musicData.Verify(m => m.DownloadArtistPictureAsync(It.IsAny<MusicDataArtistDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should report BackdropsDownloaded when backdrops are fetched and the folder is now populated")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReportBackdropsDownloaded_WhenBackdropsFetched()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.SetupSequence(b => b.HasBackdrops(artist.Name)).Returns(false).Returns(true);
        _backdropPicture.Setup(b => b.GetArtistPictureFolder(artist.Name)).Returns("C:/tmp/backdrops");
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.True(result.BackdropsDownloaded);
        _musicData.Verify(m => m.DownloadArtistBackdropsAsync(artistApi, "C:/tmp/backdrops", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should not report BackdropsDownloaded when backdrops already exist")]
    public async Task GetAndUpdateArtistDataAsync_ShouldNotReportBackdropsDownloaded_WhenBackdropsAlreadyExist()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.False(result.BackdropsDownloaded);
        _musicData.Verify(m => m.DownloadArtistBackdropsAsync(It.IsAny<MusicDataArtistDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should preserve the existing biography when the API returns a different one")]
    public async Task GetAndUpdateArtistDataAsync_ShouldPreserveExistingBiography_WhenApiBiographyDiffers()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", Biography = "manual bio", FlickrUrl = "old-flickr" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Biography = "api bio", Flickr = "new-flickr" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(sent.Biography.IsSet);
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should adopt the API biography when the current one is empty")]
    public async Task GetAndUpdateArtistDataAsync_ShouldAdoptApiBiography_WhenCurrentIsEmpty()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", Biography = string.Empty, FlickrUrl = "old-flickr" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Biography = "api bio", Flickr = "new-flickr" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(sent.Biography.IsSet);
        Assert.Equal("api bio", sent.Biography.Value);
    }

    [Fact(DisplayName = "when_api_sync_runs_user_members_formed_year_similar_and_disbanded_are_not_sent")]
    public async Task GetAndUpdateArtistDataAsync_ShouldNotSendUserOnlyFields()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid", Members = "members", FormedYear = 1960, SimilarArtists = "similar", Disbanded = true, FlickrUrl = null };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Flickr = "new-flickr", Disbanded = false };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(result.DataUpdated);
        Assert.Equal("new-flickr", sent.FlickrUrl.Value);
        Assert.False(sent.Members.IsSet);
        Assert.False(sent.FormedYear.IsSet);
        Assert.False(sent.SimilarArtists.IsSet);
        Assert.False(sent.Disbanded.IsSet);
    }

    [Fact(DisplayName = "when_artist_is_locked_no_data_is_written_but_missing_images_are_downloaded")]
    public async Task GetAndUpdateArtistDataAsync_ShouldOnlyDownloadImages_WhenArtistIsLocked()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", IsLock = true, MusicBrainzID = "old", FlickrUrl = "old-flickr" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Flickr = "new-flickr", PictureUrl = "https://example.com/pic.jpg" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.SetupSequence(p => p.PictureExists(artist.Name)).Returns(false).Returns(true);
        _pictureService.Setup(p => p.GetPictureFilePath(artist.Name)).Returns("C:/tmp/Beatles.jpg");
        _backdropPicture.SetupSequence(b => b.HasBackdrops(artist.Name)).Returns(false).Returns(true);
        _backdropPicture.Setup(b => b.GetArtistPictureFolder(artist.Name)).Returns("C:/tmp/backdrops");
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(result.DataUpdated);
        Assert.True(result.PictureDownloaded);
        Assert.True(result.BackdropsDownloaded);
        Assert.Single(_mediator.Sent<UpdateArtistGetMetaDataLastAttemptRequest>());
    }

    [Fact(DisplayName = "when_artist_matches_api_no_update_is_sent")]
    public async Task GetAndUpdateArtistDataAsync_ShouldSendNothing_WhenArtistMatchesApi()
    {
        // Arrange
        ArtistDto artist = new()
        {
            Id = 1,
            Name = "Beatles",
            MusicBrainzID = "mbid",
            FlickrUrl = "flickr",
            WikipediaUrl = "wiki",
            BornYear = 1940,
            Biography = "local bio",
            OfficialSiteUrl = "https://local.example.com",
            YoutubeUrl = "https://youtube.com/local"
        };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Flickr = "flickr", Wikipedia = "wiki", BeginYear = 1940, Biography = null, Website = null, Youtube = string.Empty };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(result.DataUpdated);
    }

    [Fact(DisplayName = "when_api_disbanded_differs_no_update_is_sent")]
    public async Task GetAndUpdateArtistDataAsync_ShouldSendNothing_WhenOnlyDisbandedDiffers()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid", Disbanded = false };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Disbanded = true };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(result.DataUpdated);
    }

    [Fact(DisplayName = "when_artist_mbid_years_and_urls_are_set_api_values_are_not_sent")]
    public async Task GetAndUpdateArtistDataAsync_ShouldNotSendMbidYearsOrUrls_WhenLocalValuesAreSet()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "local-mbid", BornYear = 1941, DiedYear = 1971, FlickrUrl = "old-flickr", YoutubeUrl = null };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "api-mbid", BeginYear = 1940, EndYear = 1970, Flickr = "new-flickr", Youtube = "new-youtube" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(sent.MusicBrainzID.IsSet);
        Assert.False(sent.BornYear.IsSet);
        Assert.False(sent.DiedYear.IsSet);
        Assert.False(sent.FlickrUrl.IsSet);
        Assert.Equal("new-youtube", sent.YoutubeUrl.Value);
    }

    [Fact(DisplayName = "when_artist_years_are_empty_api_values_are_sent")]
    public async Task GetAndUpdateArtistDataAsync_ShouldSendYears_WhenLocalYearsAreEmpty()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", BeginYear = 1940, EndYear = 1980 };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.Equal(1940, sent.BornYear.Value);
        Assert.Equal(1980, sent.DiedYear.Value);
    }

    [Theory(DisplayName = "when_local_url_is_filled_it_is_kept_and_when_empty_it_is_filled_from_the_api")]
    [InlineData("https://old.example.com", "https://new.example.com", false)]
    [InlineData(null, "https://new.example.com", true)]
    [InlineData("", "https://new.example.com", true)]
    [InlineData(null, "", false)]
    [InlineData(null, null, false)]
    public async Task GetAndUpdateArtistDataAsync_ShouldFillUrlOnlyWhenLocalIsEmptyAndApiIsNonEmpty(string? localUrl, string? apiUrl, bool expectedSet)
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid", WikipediaUrl = localUrl, FlickrUrl = "old-flickr" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Wikipedia = apiUrl, Flickr = "old-flickr" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        if (expectedSet)
        {
            UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
            Assert.Equal(apiUrl, sent.WikipediaUrl.Value);
        }
        else
        {
            Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
        }
    }

    [Fact(DisplayName = "GetAndUpdateArtistDataAsync should report PictureDownloaded independently of DataUpdated")]
    public async Task GetAndUpdateArtistDataAsync_ShouldReportPictureDownloaded_EvenWhenNoDataChanged()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", PictureUrl = "https://example.com/pic.jpg" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.SetupSequence(p => p.PictureExists(artist.Name)).Returns(false).Returns(true);
        _pictureService.Setup(p => p.GetPictureFilePath(artist.Name)).Returns("C:/tmp/Beatles.jpg");
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.True(result.PictureDownloaded);
        Assert.False(result.DataUpdated);
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
    }

    [Fact(DisplayName = "fill_empty_only_never_overwrites_urls_and_still_fills_empty_ones")]
    public async Task GetAndUpdateArtistDataAsync_FillEmptyOnly_KeepsExistingUrls()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid", WikipediaUrl = "https://mine.example.com", FlickrUrl = null, YoutubeUrl = "" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Wikipedia = "https://api.example.com", Flickr = "api-flickr", Youtube = "api-youtube" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(result.DataUpdated);
        Assert.False(sent.WikipediaUrl.IsSet);
        Assert.Equal("api-flickr", sent.FlickrUrl.Value);
        Assert.Equal("api-youtube", sent.YoutubeUrl.Value);
    }

    [Fact(DisplayName = "fill_empty_only_respects_the_lock")]
    public async Task GetAndUpdateArtistDataAsync_FillEmptyOnly_RespectsTheLock()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", IsLock = true, FlickrUrl = null };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Flickr = "api-flickr" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.False(result.DataUpdated);
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
    }

    [Fact(DisplayName = "default_mode_keeps_a_filled_url_that_differs")]
    public async Task GetAndUpdateArtistDataAsync_DefaultMode_KeepsFilledUrl()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid", WikipediaUrl = "https://mine.example.com" };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Wikipedia = "https://api.example.com" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(true);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.GetAndUpdateArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.False(result.DataUpdated);
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
    }

    [Fact(DisplayName = "refresh_fills_empty_fields_and_keeps_filled_ones")]
    public async Task RefreshArtistDataAsync_FillsEmptyFieldsOnly()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", MusicBrainzID = "mbid", WikipediaUrl = "https://mine.example.com", FlickrUrl = null, BornYear = 1941 };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Wikipedia = "https://api.example.com", Flickr = "api-flickr", BeginYear = 1940 };
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.RefreshArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(result.DataUpdated);
        Assert.False(sent.WikipediaUrl.IsSet);
        Assert.False(sent.BornYear.IsSet);
        Assert.Equal("api-flickr", sent.FlickrUrl.Value);
    }

    [Fact(DisplayName = "refresh_ignores_the_delay_between_two_api_calls")]
    public async Task RefreshArtistDataAsync_IgnoresRetryDelay()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", GetMetaDataLastAttempt = DateTime.UtcNow };
        MusicDataArtistDto artistApi = new() { MusicBrainzID = "mbid", Flickr = "api-flickr" };
        _musicData.Setup(m => m.IsApiRetryAllowed(It.IsAny<DateTime?>())).Returns(false);
        _musicData.Setup(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((artistApi, true));
        _pictureService.Setup(p => p.PictureExists(artist.Name)).Returns(true);
        _backdropPicture.Setup(b => b.HasBackdrops(artist.Name)).Returns(true);
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.RefreshArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.True(result.DataUpdated);
        _musicData.Verify(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
        Assert.Single(_mediator.Sent<UpdateArtistGetMetaDataLastAttemptRequest>());
    }

    [Fact(DisplayName = "refresh_on_a_locked_artist_does_nothing")]
    public async Task RefreshArtistDataAsync_ReturnsNone_WhenArtistIsLocked()
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "Beatles", IsLock = true };
        ArtistApiService sut = BuildService();

        // Act
        ArtistApiUpdateResult result = await sut.RefreshArtistDataAsync(artist, _pictureService.Object, _backdropPicture.Object);

        // Assert
        Assert.Equal(ArtistApiUpdateResult.None, result);
        _musicData.Verify(m => m.GetArtistAsync(It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
        _musicData.Verify(m => m.DownloadArtistPictureAsync(It.IsAny<MusicDataArtistDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _musicData.Verify(m => m.DownloadArtistBackdropsAsync(It.IsAny<MusicDataArtistDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
    }
}