using System.Runtime.CompilerServices;
using CleanArch.DevKit.Mediator.Results;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Errors;
using Rok.Application.Features.Search.Requests;
using Rok.Application.Interfaces;
using Rok.Services;
using Rok.ViewModels.Main;
using Rok.ViewModels.Search;

namespace Rok.PresentationTests.ViewModels.Main;

public class MainViewModelSearchTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<ITelemetryClient> _telemetry = new();

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private MainViewModel BuildSut() => new(
        Mock.Of<IImport>(),
        _mediator,
        new Messenger(),
        new NavigationService(_telemetry.Object),
        Mock.Of<IAppOptions>(),
        Mock.Of<IDialogService>(),
        Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>(),
        Placeholder<SearchSuggestionsViewModel>());

    private static SearchDto AlbumsOnly(int count) => new()
    {
        Albums = Enumerable.Range(1, count).Select(i => new AlbumDto { Id = i }).ToList()
    };

    // The navigation service has no frame in tests: any navigation throws right after it reports the screen,
    // so the reported screen name is what tells which destination the search chose.
    private Task SearchAsync(MainViewModel sut, SearchDto result)
    {
        _mediator.Setup<SearchRequest, Result<SearchDto>>().Returns(Result<SearchDto>.Ok(result));

        return Record.ExceptionAsync(() => sut.SearchCommand.ExecuteAsync("abc"));
    }

    [Fact(DisplayName = "when_the_search_matches_exactly_one_album_then_it_opens_the_album")]
    public async Task SearchCommand_OpensTheAlbum_WhenOnlyOneAlbumMatches()
    {
        MainViewModel sut = BuildSut();

        await SearchAsync(sut, AlbumsOnly(1));

        _telemetry.Verify(t => t.CaptureScreenAsync("AlbumPage"), Times.Once);
        _telemetry.Verify(t => t.CaptureScreenAsync("SearchPage"), Times.Never);
    }

    [Fact(DisplayName = "when_the_search_matches_several_albums_then_it_opens_the_search_results")]
    public async Task SearchCommand_OpensTheSearchResults_WhenSeveralAlbumsMatch()
    {
        MainViewModel sut = BuildSut();

        await SearchAsync(sut, AlbumsOnly(3));

        _telemetry.Verify(t => t.CaptureScreenAsync("SearchPage"), Times.Once);
        _telemetry.Verify(t => t.CaptureScreenAsync("AlbumPage"), Times.Never);
    }

    [Fact(DisplayName = "when_the_search_request_fails_then_the_command_does_not_throw_and_navigates_nowhere")]
    public async Task SearchCommand_DoesNotThrowNorNavigate_WhenTheRequestFails()
    {
        // Arrange
        MainViewModel sut = BuildSut();
        _mediator.Setup<SearchRequest, Result<SearchDto>>().Returns(Result<SearchDto>.Fail(new OperationError("search.failed", "Validation failed")));

        // Act
        Exception? exception = await Record.ExceptionAsync(() => sut.SearchCommand.ExecuteAsync("   "));

        // Assert
        Assert.Null(exception);
        _telemetry.Verify(t => t.CaptureScreenAsync(It.IsAny<string>()), Times.Never);
    }
}