using Moq;
using NAudio.Wave;
using Rok.Application.Player.Output;
using Rok.Infrastructure.Player.Output;

namespace Rok.Infrastructure.UnitTests.Player.Output;

public class AudioOutputHandleTests
{
    [Fact(DisplayName = "dispose_releases_the_owned_resource_even_when_the_player_dispose_throws")]
    public void Dispose_ReleasesOwnedResource_WhenPlayerDisposeThrows()
    {
        // Arrange
        Mock<IWavePlayer> player = new();
        player.Setup(p => p.Dispose()).Throws(new InvalidOperationException("broken"));
        Mock<IDisposable> owned = new();
        AudioOutputHandle handle = new(player.Object, "speakers", true, EAudioOutputMode.Shared, null, null, owned.Object);

        // Act
        Assert.Throws<InvalidOperationException>(handle.Dispose);

        // Assert
        owned.Verify(o => o.Dispose(), Times.Once);
    }
}