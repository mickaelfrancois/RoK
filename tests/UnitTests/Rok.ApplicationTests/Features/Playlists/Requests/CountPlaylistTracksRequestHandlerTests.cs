using Moq;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces.Repositories;

namespace Rok.ApplicationTests.Features.Playlists.Requests;

public class CountPlaylistTracksRequestHandlerTests
{
    [Fact(DisplayName = "count_handler_returns_repository_count")]
    public async Task Handle_ShouldReturnRepositoryCount()
    {
        // Arrange
        PlaylistGroupDto group = new() { Filters = [] };
        Mock<IPlaylistTrackGenerateRepository> repository = new();
        repository.Setup(r => r.CountMatchingAsync(group, It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(42);
        CountPlaylistTracksRequestHandler handler = new(repository.Object);

        // Act
        int result = await handler.Handle(new CountPlaylistTracksRequest { Group = group }, CancellationToken.None);

        // Assert
        Assert.Equal(42, result);
        repository.Verify(r => r.CountMatchingAsync(group, It.IsAny<RepositoryConnectionKind>()), Times.Once);
    }
}