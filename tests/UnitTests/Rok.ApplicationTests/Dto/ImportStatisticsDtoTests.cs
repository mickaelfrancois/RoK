namespace Rok.ApplicationTests.Dto;

public class ImportStatisticsDtoTests
{
    [Fact(DisplayName = "has_any_import_is_true_when_only_genres_were_deleted")]
    public void HasAnyImport_OnlyGenresDeleted_ShouldBeTrue()
    {
        // Arrange
        ImportStatisticsDto statistics = new() { GenresDeleted = 1 };

        // Act
        bool result = statistics.HasAnyImport;

        // Assert
        Assert.True(result);
    }

    [Fact(DisplayName = "has_any_import_is_false_when_nothing_changed")]
    public void HasAnyImport_NothingChanged_ShouldBeFalse()
    {
        // Arrange
        ImportStatisticsDto statistics = new() { FilesRead = 10 };

        // Act
        bool result = statistics.HasAnyImport;

        // Assert
        Assert.False(result);
    }
}