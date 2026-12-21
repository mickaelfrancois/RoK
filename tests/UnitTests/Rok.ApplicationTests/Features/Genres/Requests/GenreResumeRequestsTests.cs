using Microsoft.Extensions.DependencyInjection;
using Moq;
using Rok.Application;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Genres.Requests;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;
using Rok.Application.Tag;

namespace Rok.ApplicationTests.Features.Genres.Requests;

public class GenreResumeRequestsTests
{
    private static ServiceProvider BuildProvider(Mock<IPendingTagWriteRepository>? pending = null)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(pending?.Object ?? Mock.Of<IPendingTagWriteRepository>());
        services.AddSingleton(Mock.Of<IArtistRepository>());
        services.AddSingleton(Mock.Of<IGenreRepository>());
        services.AddSingleton(Mock.Of<ITrackRepository>());
        services.AddSingleton(Mock.Of<IAlbumRepository>());
        services.AddSingleton(Mock.Of<IAlbumEditRepository>());
        services.AddSingleton(Mock.Of<ITagWriter>());
        services.AddSingleton(Mock.Of<IPlayerService>());
        services.AddSingleton(Mock.Of<IImport>());
        services.AddSingleton(Mock.Of<IAppOptions>());

        return services.BuildServiceProvider();
    }

    private static async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, Mock<IPendingTagWriteRepository>? pending = null)
    {
        await using ServiceProvider provider = BuildProvider(pending);
        IMediator mediator = provider.GetRequiredService<IMediator>();

        return await mediator.Send(request);
    }

    [Theory(DisplayName = "genre_resume_and_pending_requests_with_an_invalid_id_return_a_validation_failure")]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task ResumeAndPendingRequests_InvalidId_ReturnValidationFailure(long genreId)
    {
        // Act
        Result<AlbumTagWriteOutcome> resume = await SendAsync(new ResumeGenreTagWriteRequest(genreId));
        Result<bool> pending = await SendAsync(new GetGenrePendingTagWriteRequest(genreId));

        // Assert
        resume.Should().BeFailure().And.HaveError<ValidationError>();
        pending.Should().BeFailure().And.HaveError<ValidationError>();
    }

    [Theory(DisplayName = "genre_pending_request_tells_whether_some_files_of_the_genre_wait_for_a_write")]
    [InlineData(0, false)]
    [InlineData(3, true)]
    public async Task GetGenrePendingTagWrite_Count_ReturnsTheFlag(int count, bool expected)
    {
        // Arrange
        Mock<IPendingTagWriteRepository> repository = new();
        repository.Setup(r => r.CountByGenreAsync(It.Is<IReadOnlyCollection<long>>(ids => ids.Count == 1 && ids.Contains(7)), It.IsAny<CancellationToken>())).ReturnsAsync(count);

        // Act
        Result<bool> result = await SendAsync(new GetGenrePendingTagWriteRequest(7), repository);

        // Assert
        result.Should().BeSuccess();
        Assert.Equal(expected, result.Value);
    }
}