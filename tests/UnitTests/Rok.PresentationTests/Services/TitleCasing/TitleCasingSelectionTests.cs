using Moq;
using Rok.Application.Options;
using Rok.Services;
using Rok.Shared.Enums;

namespace Rok.PresentationTests.Services.TitleCasing;

public class TitleCasingSelectionTests
{
    private readonly AppOptions _options = new();
    private readonly Mock<ITitleCasingService> _service = new();

    private TitleCasingSelection BuildSelection(ETitleCasing effective)
    {
        _service.SetupGet(s => s.Mode).Returns(effective);

        return new TitleCasingSelection(_options, _service.Object);
    }

    [Theory(DisplayName = "when_reading_the_index_then_it_is_the_effective_mode")]
    [InlineData(ETitleCasing.AsTagged, 0)]
    [InlineData(ETitleCasing.SentenceCase, 1)]
    [InlineData(ETitleCasing.TitleCase, 2)]
    public void SelectedIndex_Get_ReturnsEffectiveMode(ETitleCasing effective, int expected)
    {
        // Arrange
        TitleCasingSelection sut = BuildSelection(effective);

        // Act
        int index = sut.SelectedIndex;

        // Assert
        Assert.Equal(expected, index);
    }

    [Fact(DisplayName = "when_selecting_the_already_effective_mode_then_nothing_is_stored")]
    public void SelectedIndex_SetEffectiveMode_StoresNothing()
    {
        // Arrange
        TitleCasingSelection sut = BuildSelection(ETitleCasing.TitleCase);

        // Act
        sut.SelectedIndex = 2;

        // Assert
        Assert.Null(_options.TitleCasing);
        _service.Verify(s => s.Refresh(), Times.Never);
    }

    [Fact(DisplayName = "when_selecting_another_mode_then_it_is_stored_and_refreshed")]
    public void SelectedIndex_SetOtherMode_StoresAndRefreshes()
    {
        // Arrange
        TitleCasingSelection sut = BuildSelection(ETitleCasing.TitleCase);

        // Act
        sut.SelectedIndex = 0;

        // Assert
        Assert.Equal(ETitleCasing.AsTagged, _options.TitleCasing);
        _service.Verify(s => s.Refresh(), Times.Once);
    }

    [Theory(DisplayName = "when_the_index_is_out_of_range_then_nothing_is_stored")]
    [InlineData(-1)]
    [InlineData(3)]
    public void SelectedIndex_SetOutOfRange_StoresNothing(int value)
    {
        // Arrange
        TitleCasingSelection sut = BuildSelection(ETitleCasing.TitleCase);

        // Act
        sut.SelectedIndex = value;

        // Assert
        Assert.Null(_options.TitleCasing);
        _service.Verify(s => s.Refresh(), Times.Never);
    }
}