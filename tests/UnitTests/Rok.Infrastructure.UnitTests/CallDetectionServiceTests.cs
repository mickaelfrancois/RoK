namespace Rok.Infrastructure.UnitTests;

public class CallDetectionServiceTests
{
    [Fact(DisplayName = "diff_reports_a_new_headset_as_added")]
    public void Diff_reports_a_new_headset_as_added()
    {
        // Arrange
        string[] known = ["speakers", "mic"];
        string[] current = ["speakers", "mic", "headset-render", "headset-capture"];

        // Act
        (List<string> added, List<string> removed) = CallDetectionService.DiffEndpoints(known, current);

        // Assert
        Assert.Equal(2, added.Count);
        Assert.Contains("headset-render", added);
        Assert.Contains("headset-capture", added);
        Assert.Empty(removed);
    }

    [Fact(DisplayName = "diff_reports_an_unplugged_headset_as_removed_ignoring_case")]
    public void Diff_reports_an_unplugged_headset_as_removed_ignoring_case()
    {
        // Arrange
        string[] known = ["Speakers", "headset"];
        string[] current = ["SPEAKERS"];

        // Act
        (List<string> added, List<string> removed) = CallDetectionService.DiffEndpoints(known, current);

        // Assert
        Assert.Empty(added);
        Assert.Equal("headset", Assert.Single(removed));
    }
}