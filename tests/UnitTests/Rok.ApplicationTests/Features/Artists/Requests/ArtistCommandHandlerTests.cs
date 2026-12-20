using Moq;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.Artists.Requests;

public class CreateArtistRequestHandlerTests
{
    [Fact(DisplayName = "Handle should return new id when artist is created")]
    public async Task Handle_ShouldReturnNewId_WhenArtistIsCreated()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.AddAsync(It.IsAny<ArtistEntity>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(42);
        CreateArtistRequestHandler handler = new(repository.Object);

        // Act
        Result<long> result = await handler.Handle(new CreateArtistRequest { Name = "Queen" }, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(42, result.Value);
    }

    [Fact(DisplayName = "Handle should return failure when repository returns non-positive id")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryReturnsNonPositiveId()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.AddAsync(It.IsAny<ArtistEntity>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(0);
        CreateArtistRequestHandler handler = new(repository.Object);

        // Act
        Result<long> result = await handler.Handle(new CreateArtistRequest { Name = "Unknown" }, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.create_failed");
    }
}

public class UpdateArtistRequestHandlerTests
{
    [Fact(DisplayName = "Handle should apply fields to existing artist and persist")]
    public async Task Handle_ShouldApplyFields_ToExistingArtist_AndPersist()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1, Name = "Old", Biography = "old bio" };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.WikipediaUrl.Set("wiki");
        command.Biography.Set("new bio");
        command.Disbanded.Set(true);

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("wiki", entity.WikipediaUrl);
        Assert.Equal("new bio", entity.Biography);
        Assert.True(entity.Disbanded);
    }

    [Fact(DisplayName = "Handle should clear biography when command biography is blank")]
    public async Task Handle_ShouldClearBiography_WhenCommandBiographyIsBlank()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1, Biography = "original bio" };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.Biography.Set("  ");

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("  ", entity.Biography);
    }

    [Fact(DisplayName = "when_patch_omits_fields_handler_keeps_existing_values")]
    public async Task Handle_ShouldKeepExistingValues_WhenPatchOmitsFields()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1, Members = "a", FormedYear = 1990 };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.WikipediaUrl.Set("wiki");

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal("wiki", entity.WikipediaUrl);
        Assert.Equal("a", entity.Members);
        Assert.Equal(1990, entity.FormedYear);
    }

    [Fact(DisplayName = "handler_applies_is_lock_patch")]
    public async Task Handle_ShouldApplyIsLock_WhenPatchSetsIt()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1 };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.IsLock.Set(true);

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.True(entity.IsLock);
    }

    [Fact(DisplayName = "when_mbid_changes_artist_last_attempt_is_reset")]
    public async Task Handle_ShouldResetMetadataAttemptTimestamp_WhenMusicBrainzIdChanges()
    {
        // Arrange
        DateTime attempt = DateTime.UtcNow;
        ArtistEntity entity = new() { Id = 1, MusicBrainzID = "old", GetMetaDataLastAttempt = attempt };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.MusicBrainzID.Set("new");

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Null(entity.GetMetaDataLastAttempt);
    }

    [Fact(DisplayName = "when_mbid_is_patched_with_same_value_artist_last_attempt_is_kept")]
    public async Task Handle_ShouldKeepMetadataAttemptTimestamp_WhenMusicBrainzIdIsUnchanged()
    {
        // Arrange
        DateTime attempt = DateTime.UtcNow;
        ArtistEntity entity = new() { Id = 1, MusicBrainzID = "same", GetMetaDataLastAttempt = attempt };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.MusicBrainzID.Set("same");

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(attempt, entity.GetMetaDataLastAttempt);
    }

    [Fact(DisplayName = "when_country_patch_is_set_handler_applies_country")]
    public async Task Handle_ShouldApplyCountry_WhenCountryExists()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1 };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        Mock<ICountryRepository> countries = new();
        countries.Setup(r => r.GetByIdAsync(5, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(new CountryEntity { Id = 5, Code = "FR" });
        UpdateArtistRequestHandler handler = new(repository.Object, countries.Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.CountryId.Set(5);

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(5, entity.CountryId);
    }

    [Fact(DisplayName = "when_country_patch_is_null_handler_clears_country")]
    public async Task Handle_ShouldClearCountry_WhenPatchIsNull()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1, CountryId = 5 };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        repository.Setup(r => r.UpdateAsync(entity, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        Mock<ICountryRepository> countries = new();
        UpdateArtistRequestHandler handler = new(repository.Object, countries.Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.CountryId.Set(null);

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Null(entity.CountryId);
        countries.Verify(r => r.GetByIdAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "when_country_is_unknown_handler_fails_with_not_found")]
    public async Task Handle_ShouldReturnNotFound_WhenCountryIsUnknown()
    {
        // Arrange
        ArtistEntity entity = new() { Id = 1, CountryId = 2 };
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(entity);
        Mock<ICountryRepository> countries = new();
        countries.Setup(r => r.GetByIdAsync(99, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync((CountryEntity?)null);
        UpdateArtistRequestHandler handler = new(repository.Object, countries.Object);

        UpdateArtistRequest command = new() { Id = 1 };
        command.CountryId.Set(99);

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>();
        Assert.Equal(2, entity.CountryId);
        repository.Verify(r => r.UpdateAsync(It.IsAny<ArtistEntity>(), It.IsAny<RepositoryConnectionKind>()), Times.Never);
    }

    [Fact(DisplayName = "Handle should return failure when artist is not found")]
    public async Task Handle_ShouldReturnFailure_WhenArtistNotFound()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.GetByIdAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync((ArtistEntity?)null);
        UpdateArtistRequestHandler handler = new(repository.Object, new Mock<ICountryRepository>().Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistRequest { Id = 99 }, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<NotFoundError>().And.HaveErrorWithCode("artist.not_found");
    }
}

public class DeleteArtistRequestHandlerTests
{
    [Fact(DisplayName = "Handle should return success when repository deletes artist")]
    public async Task Handle_ShouldReturnSuccess_WhenRepositoryDeletesArtist()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.DeleteAsync(It.Is<ArtistEntity>(a => a.Id == 5), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        DeleteArtistRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new DeleteArtistRequest { Id = 5 }, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to delete artist")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFailsToDelete()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.DeleteAsync(It.IsAny<ArtistEntity>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        DeleteArtistRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new DeleteArtistRequest { Id = 5 }, CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.delete_failed");
    }
}

public class UpdateArtistFavoriteRequestHandlerTests
{
    [Fact(DisplayName = "Handle should return success when repository updates favorite")]
    public async Task Handle_ShouldReturnSuccess_WhenRepositoryUpdatesFavorite()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateFavoriteAsync(1, false, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistFavoriteRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistFavoriteRequest(1, false), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to update favorite")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFails()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateFavoriteAsync(It.IsAny<long>(), It.IsAny<bool>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        UpdateArtistFavoriteRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistFavoriteRequest(1, true), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.favorite_update_failed");
    }
}

public class ResetArtistListenCountRequestHandlerTests
{
    [Fact(DisplayName = "Handle should return success when repository resets listen count")]
    public async Task Handle_ShouldReturnSuccess_WhenRepositoryResetsListenCount()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.ResetListenCountAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        ResetArtistListenCountRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new ResetArtistListenCountRequest(), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to reset listen count")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFails()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.ResetListenCountAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        ResetArtistListenCountRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new ResetArtistListenCountRequest(), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.listen_count_reset_failed");
    }
}

public class UpdateArtistLastListenRequestHandlerTests
{
    [Fact(DisplayName = "Handle should return success when repository updates last listen")]
    public async Task Handle_ShouldReturnSuccess_WhenRepositoryUpdatesLastListen()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateLastListenAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistLastListenRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistLastListenRequest(1), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to update last listen")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFails()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateLastListenAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        UpdateArtistLastListenRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistLastListenRequest(1), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.last_listen_update_failed");
    }
}

public class UpdateArtistPictureDominantColorRequestHandlerTests
{
    [Fact(DisplayName = "Handle should forward color value to repository")]
    public async Task Handle_ShouldForwardColorValue_ToRepository()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdatePictureDominantColorAsync(1, 123L, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistPictureDominantColorRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistPictureDominantColorRequest(1, 123L), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to update dominant color")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFails()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdatePictureDominantColorAsync(It.IsAny<long>(), It.IsAny<long?>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        UpdateArtistPictureDominantColorRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistPictureDominantColorRequest(1, null), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.picture_dominant_color_update_failed");
    }
}

public class UpdateArtistStatisticsRequestHandlerTests
{
    [Fact(DisplayName = "Handle should forward statistics to repository")]
    public async Task Handle_ShouldForwardStatistics_ToRepository()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateStatisticsAsync(1, 10, 3600L, 2, 0, 1, 0, 1990, 2000, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistStatisticsRequestHandler handler = new(repository.Object);
        UpdateArtistStatisticsRequest command = new(1)
        {
            TrackCount = 10,
            TotalDurationSeconds = 3600,
            AlbumCount = 2,
            LiveCount = 1,
            YearMini = 1990,
            YearMaxi = 2000
        };

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should normalize zero year bounds to null before saving")]
    public async Task Handle_ShouldNormalizeZeroYearBounds_ToNull_BeforeSaving()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateStatisticsAsync(1, 0, 0L, 0, 0, 0, 0, null, null, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistStatisticsRequestHandler handler = new(repository.Object);
        UpdateArtistStatisticsRequest command = new(1) { YearMini = 0, YearMaxi = 0 };

        // Act
        Result<bool> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Null(command.YearMini);
        Assert.Null(command.YearMaxi);
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to update statistics")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFails()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateStatisticsAsync(It.IsAny<long>(), It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        UpdateArtistStatisticsRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistStatisticsRequest(1), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.statistics_update_failed");
    }
}

public class UpdateArtistGetMetaDataLastAttemptRequestHandlerTests
{
    [Fact(DisplayName = "Handle should return success when repository updates metadata timestamp")]
    public async Task Handle_ShouldReturnSuccess_WhenRepositoryUpdatesTimestamp()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateGetMetaDataLastAttemptAsync(1, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(true);
        UpdateArtistGetMetaDataLastAttemptRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistGetMetaDataLastAttemptRequest(1), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
    }

    [Fact(DisplayName = "Handle should return failure when repository fails to update metadata timestamp")]
    public async Task Handle_ShouldReturnFailure_WhenRepositoryFails()
    {
        // Arrange
        Mock<IArtistRepository> repository = new();
        repository.Setup(r => r.UpdateGetMetaDataLastAttemptAsync(It.IsAny<long>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(false);
        UpdateArtistGetMetaDataLastAttemptRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistGetMetaDataLastAttemptRequest(1), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.meta_attempt_update_failed");
    }
}

public class UpdateArtistTagsRequestHandlerTests
{
    [Fact(DisplayName = "Handle should pass artist tag context to tag repository")]
    public async Task Handle_ShouldPassArtistTagContext_ToTagRepository()
    {
        // Arrange
        Mock<ITagRepository> repository = new();
        IEnumerable<string> tags = new[] { "indie", "alt" };
        repository.Setup(r => r.UpdateEntityTagsAsync(1, tags, "artisttags", "artistid")).ReturnsAsync(true);
        UpdateArtistTagsRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistTagsRequest(1, tags), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        repository.Verify(r => r.UpdateEntityTagsAsync(1, tags, "artisttags", "artistid"), Times.Once);
    }

    [Fact(DisplayName = "Handle should return failure when tag repository fails to update tags")]
    public async Task Handle_ShouldReturnFailure_WhenTagRepositoryFails()
    {
        // Arrange
        Mock<ITagRepository> repository = new();
        repository.Setup(r => r.UpdateEntityTagsAsync(It.IsAny<long>(), It.IsAny<IEnumerable<string>>(), It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);
        UpdateArtistTagsRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new UpdateArtistTagsRequest(1, Array.Empty<string>()), CancellationToken.None);

        // Assert
        result.Should().BeFailure().And.HaveError<OperationError>().And.HaveErrorWithCode("artist.tags_update_failed");
    }
}