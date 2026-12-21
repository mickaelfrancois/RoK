using Rok.Application.Features.Genres.Merge;

namespace Rok.ApplicationTests.Features.Genres.Merge;

public class GenreFilterRemapTests
{
    [Fact(DisplayName = "genre_filter_remap_replaces_the_source_in_place")]
    public void Apply_SourceOnly_ReplacesItInTheSameInstance()
    {
        // Arrange
        List<long> ids = [3, 5, 8];
        List<long> sameInstance = ids;

        // Act
        bool changed = GenreFilterRemap.Apply(ids, 5, 9);

        // Assert
        Assert.True(changed);
        Assert.Same(sameInstance, ids);
        Assert.Equal(new long[] { 3, 9, 8 }, ids);
    }

    [Fact(DisplayName = "genre_filter_remap_does_not_duplicate_an_existing_target")]
    public void Apply_SourceAndTarget_KeepsOneTarget()
    {
        // Arrange
        List<long> ids = [5, 9, 8];

        // Act
        bool changed = GenreFilterRemap.Apply(ids, 5, 9);

        // Assert
        Assert.True(changed);
        Assert.Equal(new long[] { 9, 8 }, ids);
    }

    [Fact(DisplayName = "genre_filter_remap_returns_false_when_the_source_is_absent")]
    public void Apply_SourceAbsent_ChangesNothing()
    {
        // Arrange
        List<long> ids = [3, 9];

        // Act
        bool changed = GenreFilterRemap.Apply(ids, 5, 9);

        // Assert
        Assert.False(changed);
        Assert.Equal(new long[] { 3, 9 }, ids);
    }

    [Fact(DisplayName = "genre_filter_remap_ignores_an_empty_list")]
    public void Apply_EmptyList_ReturnsFalse()
    {
        // Arrange
        List<long> ids = [];

        // Act
        bool changed = GenreFilterRemap.Apply(ids, 5, 9);

        // Assert
        Assert.False(changed);
        Assert.Empty(ids);
    }
}