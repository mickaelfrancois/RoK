using CleanArch.DevKit.Mediator.Results;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Genres.Requests;
using Rok.ViewModels.Genre.Services;

namespace Rok.PresentationTests.ViewModels.Genre.Services;

public class GenreEditServiceTests
{
    [Fact(DisplayName = "UpdateFavoriteAsync should send the favorite command and update the genre state")]
    public async Task UpdateFavoriteAsync_ShouldSendCommandAndUpdateState()
    {
        // Arrange
        FakeMediator mediator = new();
        mediator.Setup<UpdateGenreFavoriteRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        GenreDto genre = new() { Id = 5, IsFavorite = false };
        GenreEditService sut = new(mediator);

        // Act
        await sut.UpdateFavoriteAsync(genre, isFavorite: true);

        // Assert
        Assert.True(genre.IsFavorite);
        UpdateGenreFavoriteRequest sent = Assert.Single(mediator.Sent<UpdateGenreFavoriteRequest>());
        Assert.Equal(5, sent.Id);
        Assert.True(sent.IsFavorite);
    }

    [Fact(DisplayName = "update_favorite_does_not_change_the_genre_when_the_command_fails")]
    public async Task UpdateFavoriteAsync_CommandFails_LeavesGenreUnchanged()
    {
        // Arrange
        FakeMediator mediator = new();
        mediator.Setup<UpdateGenreFavoriteRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("test.boom", "boom")));
        GenreDto genre = new() { Id = 5, IsFavorite = false };
        GenreEditService sut = new(mediator);

        // Act
        await sut.UpdateFavoriteAsync(genre, isFavorite: true);

        // Assert
        Assert.False(genre.IsFavorite);
    }
}