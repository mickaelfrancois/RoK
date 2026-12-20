using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Services;
using Rok.ViewModels.Artist.Services;

namespace Rok.PresentationTests.ViewModels.Artist.Services;

public class ArtistEditServiceTests
{
    private readonly FakeMediator _mediator = SuccessfulWriteMediator.ForArtists();

    private readonly Mock<IDialogService> _dialogService = new();

    private readonly Mock<IAppOptions> _appOptions = new();

    private readonly Mock<IStringResourceProvider> _strings = new();
    private readonly Mock<IArtistPictureService> _artistPictures = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();

    private ArtistEditService BuildService()
    {
        _strings.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);

        return new(_mediator, _dialogService.Object, _appOptions.Object, _strings.Object, _artistPictures.Object, _telemetry.Object, NullLogger<ArtistEditService>.Instance);
    }

    [Fact(DisplayName = "UpdateFavoriteAsync should send the favorite command and update the artist state")]
    public async Task UpdateFavoriteAsync_ShouldSendCommandAndUpdateState()
    {
        // Arrange
        ArtistDto artist = new() { Id = 5, IsFavorite = false };
        ArtistEditService sut = BuildService();

        // Act
        await sut.UpdateFavoriteAsync(artist, isFavorite: true);

        // Assert
        Assert.True(artist.IsFavorite);
        UpdateArtistFavoriteRequest sent = Assert.Single(_mediator.Sent<UpdateArtistFavoriteRequest>());
        Assert.Equal(5, sent.Id);
        Assert.True(sent.IsFavorite);
    }

    [Fact(DisplayName = "UpdateTagsAsync should send the tags command for the given artist")]
    public async Task UpdateTagsAsync_ShouldSendTagsCommand()
    {
        // Arrange
        ArtistEditService sut = BuildService();
        string[] tags = new[] { "rock", "indie" };

        // Act
        await sut.UpdateTagsAsync(id: 5, tags);

        // Assert
        UpdateArtistTagsRequest sent = Assert.Single(_mediator.Sent<UpdateArtistTagsRequest>());
        Assert.Equal(5, sent.Id);
        Assert.True(sent.Tags.SequenceEqual(tags));
    }

    [Fact(DisplayName = "UpdatePictureDominantColorAsync should send the color command")]
    public async Task UpdatePictureDominantColorAsync_ShouldSendCommand()
    {
        // Arrange
        ArtistEditService sut = BuildService();

        // Act
        await sut.UpdatePictureDominantColorAsync(id: 5, colorValue: 0xFF112233);

        // Assert
        UpdateArtistPictureDominantColorRequest sent = Assert.Single(_mediator.Sent<UpdateArtistPictureDominantColorRequest>());
        Assert.Equal(5, sent.Id);
        Assert.Equal(0xFF112233, sent.ColorValue);
    }

    [Theory(DisplayName = "OpenOfficialSiteAsync should return false when no URL is available on the artist")]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(" ", " ")]
    public async Task OpenOfficialSiteAsync_ShouldReturnFalse_WhenNoUrl(string? officialSite, string? wikipedia)
    {
        // Arrange
        ArtistDto artist = new() { Id = 1, Name = "X", OfficialSiteUrl = officialSite!, WikipediaUrl = wikipedia! };
        ArtistEditService sut = BuildService();

        // Act
        bool result = await sut.OpenOfficialSiteAsync(artist);

        // Assert
        Assert.False(result);
    }

    [Fact(DisplayName = "EditArtistAsync confirmed should mutate the artist with the edited values")]
    public async Task EditArtistAsync_Confirmed_ShouldMutateArtist()
    {
        // Arrange
        ArtistDto artist = new()
        {
            Id = 7,
            MusicBrainzID = "old-mb",
            FormedYear = 1980,
            BornYear = 1955,
            DiedYear = null,
            Disbanded = false,
            Members = "old members",
            Biography = "old bio"
        };

        ArtistEditValues edited = new()
        {
            MusicBrainzID = "new-mb",
            FormedYear = "1990",
            BornYear = "1960",
            DiedYear = "2020",
            Disbanded = true,
            Members = "new members",
            Biography = "new bio"
        };

        SetupDialog(edited);
        ArtistEditService sut = BuildService();

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        Assert.True(result.Updated);
        Assert.Equal("new-mb", artist.MusicBrainzID);
        Assert.Equal(1990, artist.FormedYear);
        Assert.Equal(1960, artist.BornYear);
        Assert.Equal(2020, artist.DiedYear);
        Assert.True(artist.Disbanded);
        Assert.Equal("new members", artist.Members);
        Assert.Equal("new bio", artist.Biography);
    }

    [Theory(DisplayName = "edit_artist_keeps_the_existing_year_when_the_input_is_not_a_plausible_year")]
    [InlineData("19x0")]
    [InlineData("-5")]
    [InlineData("12")]
    [InlineData("99999")]
    public async Task EditArtistAsync_InvalidYear_KeepsExistingYear(string typed)
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, FormedYear = 1980 };
        SetupDialog(new ArtistEditValues { FormedYear = typed });
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.Equal(1980, sent.FormedYear.Value);
        Assert.Equal(1980, artist.FormedYear);
    }

    [Fact(DisplayName = "edit_artist_clears_the_year_when_the_input_is_empty")]
    public async Task EditArtistAsync_EmptyYear_ClearsYear()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, FormedYear = 1980 };
        SetupDialog(new ArtistEditValues { FormedYear = "  " });
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        Assert.Null(artist.FormedYear);
    }

    [Fact(DisplayName = "edit_artist_does_not_touch_the_artist_when_the_update_fails")]
    public async Task EditArtistAsync_UpdateFails_LeavesArtistUnchanged()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Biography = "old bio" };
        _mediator.Setup<UpdateArtistRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        SetupDialog(new ArtistEditValues { Biography = "new bio" });
        ArtistEditService sut = BuildService();

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        Assert.False(result.Updated);
        Assert.Equal("old bio", artist.Biography);
    }

    [Fact(DisplayName = "update_favorite_does_not_change_the_artist_when_the_command_fails")]
    public async Task UpdateFavoriteAsync_CommandFails_LeavesArtistUnchanged()
    {
        // Arrange
        ArtistDto artist = new() { Id = 5, IsFavorite = false };
        _mediator.Setup<UpdateArtistFavoriteRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        ArtistEditService sut = BuildService();

        // Act
        await sut.UpdateFavoriteAsync(artist, isFavorite: true);

        // Assert
        Assert.False(artist.IsFavorite);
    }

    [Fact(DisplayName = "EditArtistAsync confirmed should send an update command with the edited fields")]
    public async Task EditArtistAsync_Confirmed_ShouldSendUpdateCommand()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7 };

        ArtistEditValues edited = new()
        {
            MusicBrainzID = "mb",
            FormedYear = "1990",
            BornYear = "1960",
            DiedYear = "2020",
            Disbanded = true,
            Members = "members",
            Biography = "bio"
        };

        SetupDialog(edited);
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.Equal(7, sent.Id);
        Assert.Equal("mb", sent.MusicBrainzID.Value);
        Assert.Equal(1990, sent.FormedYear.Value);
        Assert.Equal(1960, sent.BornYear.Value);
        Assert.Equal(2020, sent.DiedYear.Value);
        Assert.True(sent.Disbanded.Value);
        Assert.Equal("members", sent.Members.Value);
        Assert.Equal("bio", sent.Biography.Value);
    }

    [Fact(DisplayName = "EditArtistAsync confirmed should not set fields not shown in the dialog (social URLs)")]
    public async Task EditArtistAsync_Confirmed_ShouldNotSetHiddenFields()
    {
        // Arrange - a URL that the dialog never edits must stay out of the patch.
        ArtistDto artist = new()
        {
            Id = 7,
            FacebookUrl = "https://facebook.com/band",
            WikipediaUrl = "https://wikipedia.org/band",
            SimilarArtists = "Some Other Band"
        };

        SetupDialog(new ArtistEditValues { Biography = "bio", FacebookUrl = artist.FacebookUrl, WikipediaUrl = artist.WikipediaUrl });
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.False(sent.FacebookUrl.IsSet);
        Assert.False(sent.WikipediaUrl.IsSet);
        Assert.False(sent.SimilarArtists.IsSet);
    }

    [Fact(DisplayName = "edit_artist_sends_is_lock_and_only_dialog_fields")]
    public async Task EditArtistAsync_Confirmed_ShouldRoundTripIsLock()
    {
        // Arrange
        ArtistDto artist = new()
        {
            Id = 7,
            IsLock = false,
            FacebookUrl = "https://facebook.com/band",
            WikipediaUrl = "https://wikipedia.org/band"
        };

        ArtistEditValues? shown = null;

        _dialogService
            .Setup(x => x.ShowEditArtistAsync(It.IsAny<ArtistEditValues>(), It.IsAny<ArtistNameMode>(), It.IsAny<ArtistEditSuggestions>(), It.IsAny<Func<ArtistEditValues, Task<ArtistEditError?>>>(), It.IsAny<Func<string, string?>>()))
            .Callback<ArtistEditValues, ArtistNameMode, ArtistEditSuggestions, Func<ArtistEditValues, Task<ArtistEditError?>>, Func<string, string?>>((values, _, _, _, _) => shown = values)
            .ReturnsAsync(new ArtistEditValues { IsLock = true, FacebookUrl = artist.FacebookUrl, WikipediaUrl = artist.WikipediaUrl });

        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        Assert.NotNull(shown);
        Assert.False(shown.IsLock);
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(sent.IsLock.IsSet);
        Assert.True(sent.IsLock.Value);
        Assert.False(sent.FacebookUrl.IsSet);
        Assert.False(sent.WikipediaUrl.IsSet);
        Assert.True(artist.IsLock);
    }

    [Fact(DisplayName = "EditArtistAsync confirmed with a cleared biography should send an empty biography")]
    public async Task EditArtistAsync_Confirmed_ClearedBiography_ShouldSendEmpty()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Biography = "old bio" };

        SetupDialog(new ArtistEditValues { Biography = "" });
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(sent.Biography.IsSet);
        Assert.True(string.IsNullOrEmpty(sent.Biography.Value));
        Assert.True(string.IsNullOrEmpty(artist.Biography));
    }

    [Theory(DisplayName = "EditArtistAsync should map an empty year to null")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task EditArtistAsync_NonNumericYear_ShouldMapToNull(string? yearInput)
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, FormedYear = 1980 };

        SetupDialog(new ArtistEditValues { FormedYear = yearInput });
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        UpdateArtistRequest sent = Assert.Single(_mediator.Sent<UpdateArtistRequest>());
        Assert.True(sent.FormedYear.IsSet);
        Assert.Null(sent.FormedYear.Value);
        Assert.Null(artist.FormedYear);
    }

    [Fact(DisplayName = "EditArtistAsync cancelled should not send any command nor mutate the artist")]
    public async Task EditArtistAsync_Cancelled_ShouldDoNothing()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Biography = "old bio", FormedYear = 1980 };

        _dialogService
            .Setup(x => x.ShowEditArtistAsync(It.IsAny<ArtistEditValues>(), It.IsAny<ArtistNameMode>(), It.IsAny<ArtistEditSuggestions>(), It.IsAny<Func<ArtistEditValues, Task<ArtistEditError?>>>(), It.IsAny<Func<string, string?>>()))
            .ReturnsAsync((ArtistEditValues?)null);

        ArtistEditService sut = BuildService();

        // Act
        ArtistEditResult result = await sut.EditArtistAsync(artist);

        // Assert
        Assert.False(result.Updated);
        Assert.Empty(_mediator.Sent<UpdateArtistRequest>());
        Assert.Equal("old bio", artist.Biography);
        Assert.Equal(1980, artist.FormedYear);
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistEdited", It.IsAny<Dictionary<string, object>?>()), Times.Never);
    }

    [Fact(DisplayName = "edit_artist_confirmed_counts_one_artist_edit")]
    public async Task EditArtistAsync_Confirmed_ReportsArtistEdited()
    {
        // Arrange
        ArtistDto artist = new() { Id = 7, Biography = "old bio" };
        SetupDialog(new ArtistEditValues { Biography = "new bio" });
        ArtistEditService sut = BuildService();

        // Act
        await sut.EditArtistAsync(artist);

        // Assert
        _telemetry.Verify(t => t.CaptureEventAsync("Feature", "ArtistEdited", null), Times.Once);
    }

    private void SetupDialog(ArtistEditValues edited)
    {
        _dialogService
            .Setup(x => x.ShowEditArtistAsync(It.IsAny<ArtistEditValues>(), It.IsAny<ArtistNameMode>(), It.IsAny<ArtistEditSuggestions>(), It.IsAny<Func<ArtistEditValues, Task<ArtistEditError?>>>(), It.IsAny<Func<string, string?>>()))
            .ReturnsAsync(edited);
    }
}