using Microsoft.Extensions.DependencyInjection;
using Moq;
using Rok.Application;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Genre;
using Rok.Application.Features.Artists.Requests;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Tag;

namespace Rok.ApplicationTests.Features.Artists.Genre;

public class ArtistGenreRequestsTests
{
    private static ServiceProvider BuildProvider()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(Mock.Of<IPendingTagWriteRepository>());
        services.AddSingleton(Mock.Of<IArtistRepository>());
        services.AddSingleton(Mock.Of<IGenreRepository>());
        services.AddSingleton(Mock.Of<ITrackRepository>());
        services.AddSingleton(Mock.Of<IAlbumRepository>());
        services.AddSingleton(Mock.Of<IAlbumEditRepository>());
        services.AddSingleton(Mock.Of<IArtistGenreEditRepository>());
        services.AddSingleton(Mock.Of<ITagWriter>());
        services.AddSingleton(Mock.Of<IPlayerService>());
        services.AddSingleton(Mock.Of<IImport>());
        services.AddSingleton(Mock.Of<IAppOptions>());

        return services.BuildServiceProvider();
    }

    private static async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using ServiceProvider provider = BuildProvider();
        IMediator mediator = provider.GetRequiredService<IMediator>();

        return await mediator.Send(request);
    }

    [Theory(DisplayName = "genre_requests_with_an_invalid_value_return_a_validation_failure_instead_of_throwing")]
    [InlineData(0, "Jazz")]
    [InlineData(-1, "Jazz")]
    [InlineData(1, "")]
    [InlineData(1, "   ")]
    public async Task GenreRequests_InvalidValues_ReturnValidationFailure(long artistId, string genre)
    {
        // Act
        Result<ArtistGenreEditPreview> preview = await SendAsync(new GetArtistGenreEditPreviewRequest(artistId, genre));
        Result<AlbumTagWriteOutcome> edit = await SendAsync(new EditArtistGenreRequest(artistId, genre));

        // Assert
        preview.Should().BeFailure().And.HaveError<ValidationError>();
        edit.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Fact(DisplayName = "genre_requests_with_a_too_long_name_return_a_validation_failure")]
    public async Task GenreRequests_TooLongName_ReturnValidationFailure()
    {
        // Arrange
        string tooLong = new('a', AlbumEditLimits.MaxNameLength + 1);

        // Act
        Result<ArtistGenreEditPreview> preview = await SendAsync(new GetArtistGenreEditPreviewRequest(1, tooLong));
        Result<AlbumTagWriteOutcome> edit = await SendAsync(new EditArtistGenreRequest(1, tooLong));

        // Assert
        preview.Should().BeFailure().And.HaveError<ValidationError>();
        edit.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Theory(DisplayName = "resume_and_pending_requests_with_an_invalid_id_return_a_validation_failure")]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task ResumeAndPendingRequests_InvalidId_ReturnValidationFailure(long artistId)
    {
        // Act
        Result<AlbumTagWriteOutcome> resume = await SendAsync(new ResumeArtistTagWriteRequest(artistId));
        Result<bool> pending = await SendAsync(new GetArtistPendingTagWriteRequest(artistId));

        // Assert
        resume.Should().BeFailure().And.HaveError<ValidationError>();
        pending.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Theory(DisplayName = "pending_request_tells_whether_some_files_of_the_artist_wait_for_a_write")]
    [InlineData(0, false)]
    [InlineData(3, true)]
    public async Task GetArtistPendingTagWrite_Count_ReturnsTheFlag(int count, bool expected)
    {
        // Arrange
        Mock<IPendingTagWriteRepository> repository = new();
        repository.Setup(r => r.CountByArtistAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(count);
        GetArtistPendingTagWriteRequestHandler handler = new(repository.Object);

        // Act
        Result<bool> result = await handler.Handle(new GetArtistPendingTagWriteRequest(7), CancellationToken.None);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(expected, result.Value);
    }
}