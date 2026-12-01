using System.Text.Json;
using Rok.Application.Dto;
using Rok.Shared.Enums;
using Rok.ViewModels.SmartPlaylistEditor;

namespace Rok.PresentationTests.ViewModels.SmartPlaylistEditor;

public class SmartPlaylistRuleMapperTests
{
    private readonly SmartPlaylistRuleMapper _mapper = new();

    private static PlaylistFilterDto Filter(
        SmartPlaylistEntity entity,
        SmartPlaylistField field,
        SmartPlaylistFieldType fieldType,
        SmartPlaylistOperator op,
        string? value,
        string? value2 = null) => new()
        {
            Entity = entity,
            Field = field,
            FieldType = fieldType,
            Operator = op,
            Value = value,
            Value2 = value2
        };

    private static PlaylistFilterDto GenreIs(string value, string? value2 = null) =>
        Filter(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, value, value2);

    private static PlaylistGroupDto Group(string name, int position, int trackCount, SmartPlaylistSelectBy sortBy, params PlaylistFilterDto[] filters) => new()
    {
        Name = name,
        Position = position,
        TrackCount = trackCount,
        SortBy = sortBy,
        Filters = [.. filters]
    };

    private static readonly Dictionary<string, Func<List<PlaylistGroupDto>>> Corpus = new()
    {
        ["seed_radio"] =
            () =>
            [
                Group("New tracks", 0, 5, SmartPlaylistSelectBy.LeastPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "90")),
                Group("Best of", 1, 1, SmartPlaylistSelectBy.LeastPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0"))
            ],
        ["seed_bestof"] =
            () =>
            [
                Group("Best of least played", 0, 10, SmartPlaylistSelectBy.LeastPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0")),
                Group("Best of most played", 1, 2, SmartPlaylistSelectBy.MostPlayed,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0"))
            ],
        ["seed_album_of_the_year"] =
            () =>
            [
                Group("Album of the year", 0, 10, SmartPlaylistSelectBy.Random,
                    Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.Year, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Equals, "2025"))
            ],
        ["legacy_day_between"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Random,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.Between, "10", "20"))
            ],
        ["legacy_day_equals_and_not_equals"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Newest,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Day, SmartPlaylistOperator.Equals, "3", ""),
                    Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.ReleaseDate, SmartPlaylistFieldType.Day, SmartPlaylistOperator.NotEquals, "9", ""))
            ],
        ["legacy_boolean_forms"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Random,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.IsLive, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "false", ""),
                    Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.IsBestof, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.NotEquals, "true", ""),
                    Filter(SmartPlaylistEntity.Artists, SmartPlaylistField.IsFavorite, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "true", ""))
            ],
        ["old_editor_empty_second_value"] =
            () =>
            [
                Group("g", 0, 7, SmartPlaylistSelectBy.HighestRated,
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "3", ""),
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Contains, "love", ""),
                    GenreIs("Rock", ""),
                    GenreIs("Jazz", ""))
            ],
        ["between_integers"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Oldest,
                    Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.Year, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Between, "1990", "1999"))
            ],
        ["interleaved_genre_tokens"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Random,
                    GenreIs("Rock"),
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "2"),
                    GenreIs("Jazz"))
            ],
        ["name_negatives_and_contains"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Random,
                    Filter(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.NotEquals, "Pop"),
                    Filter(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.NotEquals, "Rap"),
                    Filter(SmartPlaylistEntity.Artists, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.NotContains, "x"),
                    Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.StartsWith, "a"),
                    Filter(SmartPlaylistEntity.Countries, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.EndsWith, "e"))
            ],
        ["empty_and_null_values"] =
            () =>
            [
                Group("g", 0, 5, SmartPlaylistSelectBy.Random,
                    GenreIs(string.Empty),
                    Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.ListenCount, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Equals, null),
                    Filter(SmartPlaylistEntity.Artists, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, null))
            ],
        ["zero_quota_and_no_filters"] =
            () =>
            [
                Group("", 3, 0, SmartPlaylistSelectBy.LowestRated)
            ]
    };

    public static TheoryData<string> CorpusNames => [.. Corpus.Keys];

    private static string Json(PlaylistFilterDto filter) => JsonSerializer.Serialize(filter);

    private static string[] SortedFilters(PlaylistGroupDto group) => [.. group.Filters.Select(Json).Order(StringComparer.Ordinal)];

    [Theory(DisplayName = "untouched_rules_round_trip_to_identical_json")]
    [MemberData(nameof(CorpusNames))]
    public void RoundTrip_KeepsEveryFilter(string name)
    {
        // Arrange
        List<PlaylistGroupDto> groups = Corpus[name]();

        // Act
        List<PlaylistGroupDto> result = _mapper.ToGroups(_mapper.FromGroups(groups));

        // Assert
        Assert.Equal(groups.Count, result.Count);

        for (int i = 0; i < groups.Count; i++)
        {
            Assert.Equal(groups[i].Name, result[i].Name);
            Assert.Equal(groups[i].Position, result[i].Position);
            Assert.Equal(groups[i].TrackCount, result[i].TrackCount);
            Assert.Equal(groups[i].SortBy, result[i].SortBy);
            Assert.Equal(SortedFilters(groups[i]), SortedFilters(result[i]));
        }
    }

    [Theory(DisplayName = "seed_groups_round_trip_in_exact_order")]
    [InlineData("seed_radio")]
    [InlineData("seed_bestof")]
    [InlineData("seed_album_of_the_year")]
    [InlineData("legacy_boolean_forms")]
    [InlineData("name_negatives_and_contains")]
    public void RoundTrip_KeepsSerializedGroupsIdentical(string name)
    {
        // Arrange
        List<PlaylistGroupDto> groups = Corpus[name]();

        // Act
        List<PlaylistGroupDto> result = _mapper.ToGroups(_mapper.FromGroups(groups));

        // Assert
        Assert.Equal(JsonSerializer.Serialize(groups), JsonSerializer.Serialize(result));
    }

    [Fact(DisplayName = "equals_name_filters_of_same_entity_merge_into_one_token_rule")]
    public void FromFilters_MergesEqualsNamesIntoTokens()
    {
        // Arrange
        PlaylistFilterDto[] filters = [GenreIs("Rock"), GenreIs("Trip-hop")];

        // Act
        IReadOnlyList<SmartPlaylistRule> rules = _mapper.FromFilters(filters);
        List<PlaylistFilterDto> back = _mapper.ToFilters(rules);

        // Assert
        SmartPlaylistRule rule = Assert.Single(rules);
        Assert.Equal(["Rock", "Trip-hop"], rule.Tokens);
        Assert.Equal(2, back.Count);
        Assert.All(back, filter => Assert.Equal(SmartPlaylistOperator.Equals, filter.Operator));
        Assert.Equal(["Rock", "Trip-hop"], back.Select(filter => filter.Value));
    }

    [Fact(DisplayName = "token_rule_sits_at_the_first_occurrence")]
    public void FromFilters_PlacesTokenRuleAtFirstOccurrence()
    {
        // Arrange
        PlaylistFilterDto[] filters =
        [
            GenreIs("Rock"),
            Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "2"),
            GenreIs("Jazz")
        ];

        // Act
        IReadOnlyList<SmartPlaylistRule> rules = _mapper.FromFilters(filters);

        // Assert
        Assert.Equal(2, rules.Count);
        Assert.Equal(SmartPlaylistField.Name, rules[0].Field);
        Assert.Equal(["Rock", "Jazz"], rules[0].Tokens);
        Assert.Equal(SmartPlaylistField.Score, rules[1].Field);
    }

    [Fact(DisplayName = "name_filters_of_different_entities_stay_separate_rules")]
    public void FromFilters_DoesNotMergeAcrossEntities()
    {
        // Arrange
        PlaylistFilterDto[] filters =
        [
            GenreIs("Rock"),
            Filter(SmartPlaylistEntity.Artists, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, "Muse")
        ];

        // Act
        IReadOnlyList<SmartPlaylistRule> rules = _mapper.FromFilters(filters);

        // Assert
        Assert.Equal(2, rules.Count);
        Assert.All(rules, rule => Assert.Single(rule.Tokens));
    }

    [Fact(DisplayName = "contains_and_negative_name_filters_never_become_tokens")]
    public void FromFilters_OnlyEqualsBecomesTokens()
    {
        // Arrange
        PlaylistFilterDto[] filters =
        [
            Filter(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.NotEquals, "Pop"),
            Filter(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.NotEquals, "Rap"),
            Filter(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Contains, "ro")
        ];

        // Act
        IReadOnlyList<SmartPlaylistRule> rules = _mapper.FromFilters(filters);

        // Assert
        Assert.Equal(3, rules.Count);
        Assert.All(rules, rule => Assert.False(rule.IsTokenRule));
    }

    [Fact(DisplayName = "empty_name_filter_stays_a_plain_rule_so_nothing_is_lost")]
    public void FromFilters_KeepsEmptyNameFilter()
    {
        // Act
        IReadOnlyList<SmartPlaylistRule> rules = _mapper.FromFilters([GenreIs(string.Empty)]);

        // Assert
        SmartPlaylistRule rule = Assert.Single(rules);
        Assert.False(rule.IsTokenRule);
        Assert.Equal(string.Empty, rule.Value);
    }

    [Fact(DisplayName = "stored_filter_values_are_kept_as_they_were_read")]
    public void FromFilters_KeepsStoredValues()
    {
        // Arrange
        PlaylistFilterDto filter = Filter(SmartPlaylistEntity.Albums, SmartPlaylistField.Year, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Between, "1990", "1999");

        // Act
        SmartPlaylistRule rule = Assert.Single(_mapper.FromFilters([filter]));

        // Assert
        Assert.Equal(SmartPlaylistEntity.Albums, rule.Entity);
        Assert.Equal(SmartPlaylistField.Year, rule.Field);
        Assert.Equal(SmartPlaylistFieldType.Int, rule.FieldType);
        Assert.Equal(SmartPlaylistOperator.Between, rule.Operator);
        Assert.Equal("1990", rule.Value);
        Assert.Equal("1999", rule.Value2);
    }

    [Fact(DisplayName = "to_filters_returns_new_objects")]
    public void ToFilters_DoesNotReuseSourceObjects()
    {
        // Arrange
        PlaylistFilterDto source = Filter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "3");

        // Act
        PlaylistFilterDto result = Assert.Single(_mapper.ToFilters(_mapper.FromFilters([source])));

        // Assert
        Assert.NotSame(source, result);
        Assert.Equal(Json(source), Json(result));
    }
}