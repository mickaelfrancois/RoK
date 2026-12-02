using Rok.Pages;

namespace Rok.PresentationTests.ViewModels.Player;

public class PlayerViewSpaceShortcutTests
{
    [Fact(DisplayName = "space_toggles_playback_when_nothing_is_focused")]
    public void ShouldHandleSpaceForPlayback_NothingFocused_ReturnsTrue()
    {
        // Act
        bool result = PlayerView.ShouldHandleSpaceForPlayback(null);

        // Assert
        Assert.True(result);
    }

    [Fact(DisplayName = "space_toggles_playback_when_a_non_interactive_element_is_focused")]
    public void ShouldHandleSpaceForPlayback_PlainElement_ReturnsTrue()
    {
        // Act
        bool result = PlayerView.ShouldHandleSpaceForPlayback(new object());

        // Assert
        Assert.True(result);
    }
}