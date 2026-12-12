using Microsoft.Extensions.DependencyInjection;
using Rok.ViewModels.Track.Services;

namespace Rok.PresentationTests.ViewModels;

public sealed class TrackScoreRegistryWiringTests : IDisposable
{
    private readonly ListWiringFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact(DisplayName = "score_registry_resolved_by_AddLogic_is_the_real_singleton")]
    public void ScoreRegistry_ResolvedByAddLogic_IsTheRealSingleton()
    {
        // Arrange
        // Act
        ITrackScoreRegistry first = _fixture.Provider.GetRequiredService<ITrackScoreRegistry>();
        ITrackScoreRegistry second = _fixture.Provider.GetRequiredService<ITrackScoreRegistry>();

        // Assert
        Assert.IsType<TrackScoreRegistry>(first);
        Assert.Same(first, second);
    }
}