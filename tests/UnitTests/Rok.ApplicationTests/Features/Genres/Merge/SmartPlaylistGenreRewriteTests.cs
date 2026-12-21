using Rok.Application.Dto;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Genres.Merge;
using Rok.Shared.Enums;

namespace Rok.ApplicationTests.Features.Genres.Merge;

public class SmartPlaylistGenreRewriteTests
{
    private static PlaylistFilterDto Filter(SmartPlaylistOperator op, string? value, SmartPlaylistEntity entity = SmartPlaylistEntity.Genres, SmartPlaylistField field = SmartPlaylistField.Name)
    {
        return new PlaylistFilterDto { Entity = entity, Field = field, Operator = op, Value = value };
    }

    private static List<PlaylistGroupDto> Groups(params PlaylistFilterDto[] filters)
    {
        return [new PlaylistGroupDto { Filters = [.. filters] }];
    }

    [Theory(DisplayName = "genre_rewrite_replaces_the_old_name_in_genre_name_filters")]
    [InlineData(SmartPlaylistOperator.Equals, " hip hop ", "Hip-Hop")]
    [InlineData(SmartPlaylistOperator.NotEquals, "Hip Hop", "Hip-Hop")]
    [InlineData(SmartPlaylistOperator.Contains, "%hip hop%", "%Hip-Hop%")]
    [InlineData(SmartPlaylistOperator.StartsWith, "Hip Hop%", "Hip-Hop%")]
    [InlineData(SmartPlaylistOperator.EndsWith, "%Hip Hop", "%Hip-Hop")]
    public void Apply_GenreNameFilter_IsRewritten(SmartPlaylistOperator op, string value, string expected)
    {
        // Arrange
        var groups = Groups(Filter(op, value));

        // Act
        bool changed = SmartPlaylistGenreRewrite.Apply(groups, "Hip Hop", "Hip-Hop");

        // Assert
        Assert.True(changed);
        Assert.Equal(expected, groups[0].Filters[0].Value);
    }

    [Fact(DisplayName = "genre_rewrite_leaves_artist_filters_and_other_genre_names_untouched")]
    public void Apply_OtherFilters_AreNotTouched()
    {
        // Arrange
        var groups = Groups(
            Filter(SmartPlaylistOperator.Equals, "Hip Hop", SmartPlaylistEntity.Artists),
            Filter(SmartPlaylistOperator.Equals, "Hip Hop", SmartPlaylistEntity.Albums),
            Filter(SmartPlaylistOperator.Equals, "Jazz"),
            Filter(SmartPlaylistOperator.Equals, "Hip Hop", field: SmartPlaylistField.TrackCount));

        // Act
        bool changed = SmartPlaylistGenreRewrite.Apply(groups, "Hip Hop", "Hip-Hop");

        // Assert
        Assert.False(changed);
        Assert.All(groups[0].Filters.Take(2), f => Assert.Equal("Hip Hop", f.Value));
        Assert.Equal("Jazz", groups[0].Filters[2].Value);
        Assert.Equal("Hip Hop", groups[0].Filters[3].Value);
    }

    [Fact(DisplayName = "genre_rewrite_ignores_an_empty_old_name")]
    public void Apply_EmptyOldName_ChangesNothing()
    {
        // Arrange
        var groups = Groups(Filter(SmartPlaylistOperator.Contains, "Rock"));

        // Act
        bool changed = SmartPlaylistGenreRewrite.Apply(groups, string.Empty, "Pop");

        // Assert
        Assert.False(changed);
        Assert.Equal("Rock", groups[0].Filters[0].Value);
    }

    [Theory(DisplayName = "genre_impact_lists_filters_on_source_or_target")]
    [InlineData(SmartPlaylistOperator.Equals, "hip hop", true)]
    [InlineData(SmartPlaylistOperator.NotEquals, " Hip-Hop ", false)]
    [InlineData(SmartPlaylistOperator.Contains, "%Hip%", false)]
    [InlineData(SmartPlaylistOperator.StartsWith, "Hip-%", false)]
    [InlineData(SmartPlaylistOperator.EndsWith, "%Hop", false)]
    public void Describe_GenreNameFilter_IsListed(SmartPlaylistOperator op, string value, bool rewritten)
    {
        // Arrange
        var groups = Groups(Filter(op, value));

        // Act
        SmartPlaylistMergeImpact? impact = SmartPlaylistGenreRewrite.Describe(7, "Mix", groups, "Hip Hop", "Hip-Hop");

        // Assert
        Assert.NotNull(impact);
        Assert.Equal(7, impact.PlaylistId);
        Assert.Equal("Mix", impact.Name);
        Assert.Equal(rewritten, impact.IsRewritten);
    }

    [Fact(DisplayName = "genre_impact_ignores_artist_filters_and_leaves_groups_unmodified")]
    public void Describe_ArtistFilter_IsNotListedAndGroupsAreUnchanged()
    {
        // Arrange
        var unrelated = Groups(Filter(SmartPlaylistOperator.Equals, "Hip Hop", SmartPlaylistEntity.Artists));
        var related = Groups(Filter(SmartPlaylistOperator.Equals, "Hip Hop"));

        // Act
        SmartPlaylistMergeImpact? none = SmartPlaylistGenreRewrite.Describe(1, "A", unrelated, "Hip Hop", "Hip-Hop");
        SmartPlaylistMergeImpact? some = SmartPlaylistGenreRewrite.Describe(2, "B", related, "Hip Hop", "Hip-Hop");

        // Assert
        Assert.Null(none);
        Assert.NotNull(some);
        Assert.Equal("Hip Hop", related[0].Filters[0].Value);
    }
}