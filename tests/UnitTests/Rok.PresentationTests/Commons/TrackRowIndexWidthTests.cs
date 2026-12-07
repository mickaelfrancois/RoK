using Rok.Commons;

namespace Rok.PresentationTests.Commons;

public class TrackRowIndexWidthTests
{
    [Theory(DisplayName = "for_keeps_the_base_width_up_to_two_digits")]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(99)]
    public void For_KeepsTheBaseWidth_UpToTwoDigits(int largestNumber)
    {
        // Act
        double width = TrackRowIndexWidth.For(largestNumber);

        // Assert
        Assert.Equal(15, width);
    }

    [Theory(DisplayName = "for_widens_the_column_for_each_extra_digit")]
    [InlineData(100, 23)]
    [InlineData(999, 23)]
    [InlineData(1000, 31)]
    public void For_WidensTheColumn_ForEachExtraDigit(int largestNumber, double expected)
    {
        // Act
        double width = TrackRowIndexWidth.For(largestNumber);

        // Assert
        Assert.Equal(expected, width);
    }
}