using Dapper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists.Requests;
using Rok.Domain.Entities;
using Rok.Infrastructure.Repositories;
using Rok.Shared.Enums;

namespace Rok.Infrastructure.UnitTests.Repositories;

public class PlaylistTrackGenerateRepositoryTests
{
    private static PlaylistTrackGenerateRepository CreateRepository(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, fixture.Connection, NullLogger<PlaylistTrackGenerateRepository>.Instance, TimeProvider.System);

    private static GeneratePlaylistTracksRequest BuildQuery(int count, SmartPlaylistSelectBy sort = SmartPlaylistSelectBy.Random, params PlaylistFilterDto[] filters) =>
        new()
        {
            PlaylistTrackCount = count,
            Group = new PlaylistGroupDto
            {
                SortBy = sort,
                Filters = filters.ToList()
            }
        };

    private static PlaylistGroupDto BuildGroup(params PlaylistFilterDto[] filters) =>
        new()
        {
            SortBy = SmartPlaylistSelectBy.Random,
            Filters = filters.ToList()
        };

    private static async Task PrepareCountDataAsync(SqliteDatabaseFixture fixture)
    {
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id IN (1, 2)");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 2 WHERE id = 3");
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET countryId = 1 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 10 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 50 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 90 WHERE id = 3");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @recent WHERE id = 1", new { recent = DateTime.UtcNow.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @old WHERE id = 2", new { old = DateTime.UtcNow.AddDays(-30) });
    }

    [Fact(DisplayName = "generate_emits_the_expected_sql_for_filters_sort_and_limit")]
    public async Task Generate_ShouldEmitExpectedSql_ForFiltersSortAndLimit()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        CapturingLogger logger = new();
        PlaylistTrackGenerateRepository repo = new(fixture.Connection, fixture.Connection, logger, TimeProvider.System);
        PlaylistFilterDto name = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "The First Album"
        };
        PlaylistFilterDto count = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.ListenCount,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.GreaterThan,
            Value = "3"
        };
        PlaylistFilterDto between = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.Score,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.Between,
            Value = "1",
            Value2 = "5"
        };
        string expected = repo.GetSelectQuery()
            + " WHERE 1=1 "
            + " AND ( " + " (Albums.Name = @param0) " + " ) "
            + " AND Albums.ListenCount > @param1 "
            + " AND Tracks.Score BETWEEN @param2 AND @param3 "
            + " ORDER BY tracks.listencount DESC, RANDOM() "
            + " LIMIT 7 ";

        // Act
        await repo.GenerateAsync(BuildQuery(7, SmartPlaylistSelectBy.MostPlayed, name, count, between));

        // Assert
        Assert.Equal(expected, logger.Queries.Single());
    }

    [Theory(DisplayName = "count_matches_generate_without_limit")]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.ListenCount, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "3", null)]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.ListenCount, SmartPlaylistFieldType.Int, SmartPlaylistOperator.LessThan, "5", null)]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.IsFavorite, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "True", null)]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.IsFavorite, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.NotEquals, "True", null)]
    [InlineData(SmartPlaylistEntity.Artists, SmartPlaylistField.IsFavorite, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "true", null)]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.IsLive, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "true", null)]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Date, SmartPlaylistOperator.GreaterThan, "2000/01/01", null)]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Date, SmartPlaylistOperator.LessThan, "2000/01/01", null)]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.LessThan, "7", null)]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "7", null)]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.Between, "0", "7")]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Between, "20", "60")]
    [InlineData(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between, "2000/01/01", "2100/01/01")]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, "The First Album", null)]
    [InlineData(SmartPlaylistEntity.Albums, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Contains, "First", null)]
    [InlineData(SmartPlaylistEntity.Artists, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, "Artist B", null)]
    [InlineData(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, "Jazz", null)]
    [InlineData(SmartPlaylistEntity.Countries, SmartPlaylistField.Code, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, "FR", null)]
    public async Task CountMatching_ShouldEqualGenerateWithoutLimit(SmartPlaylistEntity entity, SmartPlaylistField field, SmartPlaylistFieldType fieldType, SmartPlaylistOperator op, string value, string? value2)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await PrepareCountDataAsync(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = entity,
            Field = field,
            FieldType = fieldType,
            Operator = op,
            Value = value,
            Value2 = value2
        };

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(generated.Count, count);
    }

    [Fact(DisplayName = "count_matches_generate_with_several_name_filters_combined_with_or")]
    public async Task CountMatching_MultipleNameFilters_ShouldEqualGenerate()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto first = new()
        {
            Entity = SmartPlaylistEntity.Artists,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "Artist B"
        };
        PlaylistFilterDto second = new()
        {
            Entity = SmartPlaylistEntity.Artists,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "Artist A"
        };

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(first, second));
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, first, second));

        // Assert
        Assert.Equal(generated.Count, count);
        Assert.True(count > 1);
    }

    [Fact(DisplayName = "count_without_filters_returns_all_tracks")]
    public async Task CountMatching_WithoutFilters_ShouldReturnAllTracks()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup());

        // Assert
        Assert.Equal(3, count);
    }

    [Fact(DisplayName = "count_ignores_empty_name_filter_like_generate")]
    public async Task CountMatching_EmptyNameFilter_ShouldBeIgnoredLikeGenerate()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = string.Empty
        };

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(3, count);
        Assert.Equal(generated.Count, count);
    }

    [Fact(DisplayName = "count_uses_time_provider_for_day_filters")]
    public async Task CountMatching_DayFilter_ShouldUseTimeProvider()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 4, 15, 12, 0, 0, TimeSpan.Zero));
        PlaylistTrackGenerateRepository repo = new(fixture.Connection, fixture.Connection, NullLogger<PlaylistTrackGenerateRepository>.Instance, timeProvider);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @recent WHERE id = 1", new { recent = timeProvider.GetUtcNow().UtcDateTime.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @old WHERE id = 2", new { old = timeProvider.GetUtcNow().UtcDateTime.AddDays(-30) });
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.LastListen,
            FieldType = SmartPlaylistFieldType.Day,
            Operator = SmartPlaylistOperator.LessThan,
            Value = "7"
        };

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(1, count);
        Assert.Equal(generated.Count, count);
    }

    private sealed class CapturingLogger : ILogger<PlaylistTrackGenerateRepository>
    {
        public List<string> Queries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            string message = formatter(state, exception);

            if (message.StartsWith("Query: ", StringComparison.Ordinal))
                Queries.Add(message["Query: ".Length..]);
        }
    }

    [Fact(DisplayName = "Generate should respect the requested track count limit")]
    public async Task Generate_ShouldRespectRequestedTrackCountLimit()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(2));

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact(DisplayName = "Generate should include related album artist and genre names")]
    public async Task Generate_ShouldIncludeRelatedAlbumArtistAndGenreNames()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10));

        // Assert
        Assert.NotEmpty(result);
        Assert.All(result, t => Assert.False(string.IsNullOrEmpty(t.AlbumName)));
        Assert.All(result, t => Assert.False(string.IsNullOrEmpty(t.ArtistName)));
    }

    [Fact(DisplayName = "generate_should_project_album_replay_gain")]
    public async Task Generate_ShouldProjectAlbumReplayGain()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Albums SET replayGainAlbumGain = -4.5, replayGainAlbumPeak = 1.05");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10));

        // Assert
        Assert.NotEmpty(result);
        Assert.All(result, t => Assert.Equal(-4.5, t.ReplayGainAlbumGain));
        Assert.All(result, t => Assert.Equal(1.05, t.ReplayGainAlbumPeak));
    }

    [Fact(DisplayName = "Generate should filter tracks by a numeric comparison on albums")]
    public async Task Generate_ShouldFilterTracks_ByNumericComparisonOnAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.ListenCount,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.GreaterThan,
            Value = "3"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Single(result);
        Assert.Equal(2, result[0].AlbumId);
    }

    [Fact(DisplayName = "Generate should apply a name contains filter on albums")]
    public async Task Generate_ShouldApplyNameContainsFilter_OnAlbums()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Contains,
            Value = "First"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.NotEmpty(result);
        Assert.All(result, t => Assert.Contains("First", t.AlbumName));
    }

    [Fact(DisplayName = "Generate sorted by Newest should order tracks by creation date descending")]
    public async Task Generate_SortedByNewest_ShouldOrderTracksByCreationDateDescending()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Newest));

        // Assert
        List<DateTime> dates = result.Select(t => t.CreatDate).ToList();
        for (int i = 0; i < dates.Count - 1; i++)
        {
            Assert.True(dates[i] >= dates[i + 1]);
        }
    }

    [Theory(DisplayName = "Generate should apply name filter operators on albums")]
    [InlineData(SmartPlaylistOperator.Equals, "The First Album", new long[] { 1, 2 })]
    [InlineData(SmartPlaylistOperator.NotEquals, "The First Album", new long[] { 3 })]
    [InlineData(SmartPlaylistOperator.NotContains, "First", new long[] { 3 })]
    [InlineData(SmartPlaylistOperator.StartsWith, "The", new long[] { 1, 2 })]
    [InlineData(SmartPlaylistOperator.EndsWith, "Sounds", new long[] { 3 })]
    public async Task Generate_NameFilterOperators_OnAlbums(SmartPlaylistOperator op, string value, long[] expectedTrackIds)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = op,
            Value = value
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedTrackIds.OrderBy(x => x), result.Select(t => t.Id).OrderBy(x => x));
    }

    private static async Task PrepareTrackTitlesAsync(SqliteDatabaseFixture fixture)
    {
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET title = 'Morning Light' WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET title = 'Morning Rain' WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET title = 'Night Drive' WHERE id = 3");
    }

    private static PlaylistFilterDto BuildTrackNameFilter(SmartPlaylistOperator op, string value) =>
        new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = op,
            Value = value
        };

    [Theory(DisplayName = "generate_applies_name_filter_operators_on_tracks")]
    [InlineData(SmartPlaylistOperator.Equals, "Morning Light", new long[] { 1 })]
    [InlineData(SmartPlaylistOperator.Contains, "Rain", new long[] { 2 })]
    [InlineData(SmartPlaylistOperator.StartsWith, "Morning", new long[] { 1, 2 })]
    [InlineData(SmartPlaylistOperator.EndsWith, "Drive", new long[] { 3 })]
    [InlineData(SmartPlaylistOperator.NotEquals, "Morning Light", new long[] { 2, 3 })]
    [InlineData(SmartPlaylistOperator.NotContains, "Morning", new long[] { 3 })]
    public async Task Generate_NameFilterOperators_OnTracks(SmartPlaylistOperator op, string value, long[] expectedTrackIds)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await PrepareTrackTitlesAsync(fixture);
        PlaylistFilterDto filter = BuildTrackNameFilter(op, value);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedTrackIds.OrderBy(x => x), result.Select(t => t.Id).OrderBy(x => x));
    }

    [Theory(DisplayName = "count_applies_name_filter_on_tracks")]
    [InlineData(SmartPlaylistOperator.Equals, "Morning Light", 1)]
    [InlineData(SmartPlaylistOperator.Contains, "Rain", 1)]
    [InlineData(SmartPlaylistOperator.StartsWith, "Morning", 2)]
    [InlineData(SmartPlaylistOperator.EndsWith, "Drive", 1)]
    [InlineData(SmartPlaylistOperator.NotEquals, "Morning Light", 2)]
    [InlineData(SmartPlaylistOperator.NotContains, "Morning", 1)]
    public async Task CountMatching_NameFilterOperators_OnTracks(SmartPlaylistOperator op, string value, int expectedCount)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await PrepareTrackTitlesAsync(fixture);
        PlaylistFilterDto filter = BuildTrackNameFilter(op, value);

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedCount, count);
        Assert.Equal(expectedCount, generated.Count);
    }

    [Fact(DisplayName = "count_and_generate_ignore_empty_track_name_filter")]
    public async Task Generate_EmptyTrackNameFilter_ShouldBeIgnored()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await PrepareTrackTitlesAsync(fixture);
        PlaylistFilterDto filter = BuildTrackNameFilter(SmartPlaylistOperator.Equals, string.Empty);

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(3, count);
        Assert.Equal(3, generated.Count);
    }

    [Fact(DisplayName = "generate_emits_track_title_column_for_track_name_filter")]
    public async Task Generate_TrackNameFilter_ShouldEmitTitleColumn()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        CapturingLogger logger = new();
        PlaylistTrackGenerateRepository repo = new(fixture.Connection, fixture.Connection, logger, TimeProvider.System);
        PlaylistFilterDto filter = BuildTrackNameFilter(SmartPlaylistOperator.Equals, "Morning Light");

        // Act
        await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        string query = logger.Queries.Single();
        Assert.Contains("(tracks.title = @param0)", query);
        Assert.DoesNotContain("Tracks.Name", query);
    }

    [Fact(DisplayName = "Generate should combine multiple name filters within a group with OR")]
    public async Task Generate_MultipleNameFilters_ShouldUseOrWithinGroup()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto first = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "The First Album"
        };
        PlaylistFilterDto second = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "Second Sounds"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, first, second));

        // Assert
        Assert.Equal(3, result.Count);
    }

    private static PlaylistFilterDto BuildNameFilter(SmartPlaylistEntity entity, SmartPlaylistOperator op, string value) =>
        new()
        {
            Entity = entity,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = op,
            Value = value
        };

    private static async Task AssertGenerateAndCountAsync(SqliteDatabaseFixture fixture, long[] expectedTrackIds, params PlaylistFilterDto[] filters)
    {
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);

        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10000, SmartPlaylistSelectBy.Random, filters));
        int count = await repo.CountMatchingAsync(BuildGroup(filters));

        Assert.Equal(expectedTrackIds.OrderBy(x => x), generated.Select(t => t.Id).OrderBy(x => x));
        Assert.Equal(expectedTrackIds.Length, count);
    }

    [Fact(DisplayName = "two_not_equals_name_filters_exclude_each_value")]
    public async Task Generate_TwoNotEqualsNameFilters_ShouldExcludeEachValue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistFilterDto first = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.NotEquals, "The First Album");
        PlaylistFilterDto second = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.NotEquals, "Another Album");

        // Act + Assert
        await AssertGenerateAndCountAsync(fixture, [3], first, second);
    }

    [Fact(DisplayName = "two_not_contains_name_filters_exclude_each_value")]
    public async Task Generate_TwoNotContainsNameFilters_ShouldExcludeEachValue()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistFilterDto first = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.NotContains, "First");
        PlaylistFilterDto second = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.NotContains, "Another");

        // Act + Assert
        await AssertGenerateAndCountAsync(fixture, [3], first, second);
    }

    [Fact(DisplayName = "two_not_equals_genre_filters_keep_the_other_genres")]
    public async Task Generate_TwoNotEqualsGenreFilters_ShouldKeepOtherGenres()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET name = 'Rock' WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET name = 'Jazz' WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id IN (1, 3)");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 2 WHERE id = 2");
        PlaylistFilterDto rock = BuildNameFilter(SmartPlaylistEntity.Genres, SmartPlaylistOperator.NotEquals, "Rock");
        PlaylistFilterDto blues = BuildNameFilter(SmartPlaylistEntity.Genres, SmartPlaylistOperator.NotEquals, "Blues");

        // Act + Assert
        await AssertGenerateAndCountAsync(fixture, [2], rock, blues);
    }

    [Fact(DisplayName = "positive_name_filters_stay_combined_with_or_and_negative_ones_with_and")]
    public async Task Generate_MixedNameFilters_ShouldCombinePositiveWithOrAndNegativeWithAnd()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistFilterDto artistA = BuildNameFilter(SmartPlaylistEntity.Artists, SmartPlaylistOperator.Equals, "Artist A");
        PlaylistFilterDto artistB = BuildNameFilter(SmartPlaylistEntity.Artists, SmartPlaylistOperator.Equals, "Artist B");
        PlaylistFilterDto notArtistB = BuildNameFilter(SmartPlaylistEntity.Artists, SmartPlaylistOperator.NotEquals, "Artist B");

        // Act + Assert
        await AssertGenerateAndCountAsync(fixture, [1, 2], artistA, artistB, notArtistB);
    }

    [Fact(DisplayName = "negative_name_filters_keep_tracks_without_value")]
    public async Task Generate_TwoNotEqualsGenreFilters_ShouldKeepTracksWithoutGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET name = 'Rock' WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET name = 'Jazz' WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 2 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = NULL WHERE id = 3");
        PlaylistFilterDto rock = BuildNameFilter(SmartPlaylistEntity.Genres, SmartPlaylistOperator.NotEquals, "Rock");
        PlaylistFilterDto blues = BuildNameFilter(SmartPlaylistEntity.Genres, SmartPlaylistOperator.NotEquals, "Blues");

        // Act + Assert
        await AssertGenerateAndCountAsync(fixture, [2, 3], rock, blues);
    }

    [Fact(DisplayName = "not_contains_name_filter_keeps_tracks_without_value")]
    public async Task Generate_NotContainsGenreFilter_ShouldKeepTracksWithoutGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET name = 'Rock' WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET name = 'Jazz' WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 2 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = NULL WHERE id = 3");
        PlaylistFilterDto notRock = BuildNameFilter(SmartPlaylistEntity.Genres, SmartPlaylistOperator.NotContains, "Roc");

        // Act + Assert
        await AssertGenerateAndCountAsync(fixture, [2, 3], notRock);
    }

    [Fact(DisplayName = "not_equals_number_filter_keeps_tracks_without_value")]
    public async Task Generate_NotEqualsAlbumYearFilter_ShouldKeepAlbumsWithoutYear()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Albums SET year = 2000");
        await fixture.Connection.ExecuteAsync("UPDATE Albums SET year = NULL WHERE id = (SELECT albumId FROM Tracks WHERE id = 3)");
        long[] expected = (await fixture.Connection.QueryAsync<long>("SELECT id FROM Tracks WHERE albumId = (SELECT albumId FROM Tracks WHERE id = 3) ORDER BY id")).ToArray();
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Albums, SmartPlaylistField.Year, SmartPlaylistFieldType.Int, SmartPlaylistOperator.NotEquals, "2000");

        // Act + Assert
        Assert.NotEmpty(expected);
        await AssertGenerateAndCountAsync(fixture, expected, filter);
    }

    [Fact(DisplayName = "career_start_filter_falls_back_on_the_birth_year_when_the_formed_year_is_missing")]
    public async Task Generate_FormedYearFilter_ShouldFallBackOnBornYear()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET formedYear = NULL, bornYear = NULL");
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET formedYear = 1990, bornYear = 1960 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET formedYear = NULL, bornYear = 1975 WHERE id = 2");
        long[] expected = (await fixture.Connection.QueryAsync<long>("SELECT id FROM Tracks WHERE artistId = 2 ORDER BY id")).ToArray();
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Artists, SmartPlaylistField.FormedYear, SmartPlaylistFieldType.Int, SmartPlaylistOperator.LessThan, "1980");

        // Act + Assert
        Assert.NotEmpty(expected);
        await AssertGenerateAndCountAsync(fixture, expected, filter);
    }

    [Fact(DisplayName = "generate_emits_positive_block_then_one_and_clause_per_negative_name_filter")]
    public async Task Generate_MixedNameFilters_ShouldEmitExpectedSql()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        CapturingLogger logger = new();
        PlaylistTrackGenerateRepository repo = new(fixture.Connection, fixture.Connection, logger, TimeProvider.System);
        PlaylistFilterDto positive = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.Equals, "The First Album");
        PlaylistFilterDto notEquals = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.NotEquals, "Second Sounds");
        PlaylistFilterDto notContains = BuildNameFilter(SmartPlaylistEntity.Albums, SmartPlaylistOperator.NotContains, "Another");
        string expected = repo.GetSelectQuery()
            + " WHERE 1=1 "
            + " AND ( " + " (Albums.Name = @param0) " + " ) "
            + " AND (Albums.Name IS NULL OR Albums.Name != @param1) "
            + @" AND (Albums.Name IS NULL OR Albums.Name NOT LIKE @param2 ESCAPE '\') "
            + " ORDER BY tracks.listencount DESC, RANDOM() "
            + " LIMIT 7 ";

        // Act
        await repo.GenerateAsync(BuildQuery(7, SmartPlaylistSelectBy.MostPlayed, positive, notEquals, notContains));

        // Assert
        Assert.Equal(expected, logger.Queries.Single());
    }

    [Fact(DisplayName = "Generate should filter by artist name")]
    public async Task Generate_NameFilter_OnArtists()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Artists,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "Artist B"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Single(result);
        Assert.Equal(2, result[0].ArtistId);
    }

    [Fact(DisplayName = "Generate should filter by genre name")]
    public async Task Generate_NameFilter_OnGenres()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id IN (1, 2)");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 2 WHERE id = 3");
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Genres,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "Jazz"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Single(result);
        Assert.Equal(3, result[0].Id);
    }

    [Fact(DisplayName = "Generate should filter by country code")]
    public async Task Generate_NameFilter_OnCountries()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET countryId = 1 WHERE id = 1");
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Countries,
            Field = SmartPlaylistField.Code,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Equals,
            Value = "FR"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, t => Assert.Equal(1, t.ArtistId));
    }

    [Theory(DisplayName = "Generate should apply int filter operators on album listen count")]
    [InlineData(SmartPlaylistOperator.LessThan, 5, 2)]
    [InlineData(SmartPlaylistOperator.Equals, 5, 1)]
    [InlineData(SmartPlaylistOperator.NotEquals, 0, 1)]
    public async Task Generate_IntFilterOperators(SmartPlaylistOperator op, int value, int expectedCount)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.ListenCount,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = op,
            Value = value.ToString()
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedCount, result.Count);
    }

    [Theory(DisplayName = "Generate should apply bool filter operators on album favorite flag")]
    [InlineData(SmartPlaylistOperator.Equals, "True", 1)]
    [InlineData(SmartPlaylistOperator.Equals, "False", 2)]
    [InlineData(SmartPlaylistOperator.NotEquals, "True", 2)]
    public async Task Generate_BoolFilterOperators(SmartPlaylistOperator op, string value, int expectedCount)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Albums,
            Field = SmartPlaylistField.IsFavorite,
            FieldType = SmartPlaylistFieldType.Bool,
            Operator = op,
            Value = value
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedCount, result.Count);
    }

    [Theory(DisplayName = "Generate should apply date filter operators on track creation date")]
    [InlineData(SmartPlaylistOperator.GreaterThan, -1, 3)]
    [InlineData(SmartPlaylistOperator.LessThan, 1, 3)]
    [InlineData(SmartPlaylistOperator.Equals, -10, 0)]
    [InlineData(SmartPlaylistOperator.NotEquals, -10, 3)]
    public async Task Generate_DateFilterOperators(SmartPlaylistOperator op, int dayOffset, int expectedCount)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        DateOnly reference = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dayOffset);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.CreatDate,
            FieldType = SmartPlaylistFieldType.Date,
            Operator = op,
            Value = reference.ToString("yyyy/MM/dd")
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedCount, result.Count);
    }

    [Theory(DisplayName = "Generate should apply day filter operators with inverted comparison semantic")]
    [InlineData(SmartPlaylistOperator.LessThan, 7, 1)]
    [InlineData(SmartPlaylistOperator.GreaterThan, 7, 2)]
    [InlineData(SmartPlaylistOperator.Equals, 7, 0)]
    [InlineData(SmartPlaylistOperator.NotEquals, 7, 2)]
    public async Task Generate_DayFilterOperators(SmartPlaylistOperator op, int dayValue, int expectedCount)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        DateTime now = DateTime.UtcNow;
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @recent WHERE id = 1", new { recent = now.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @old WHERE id = 2", new { old = now.AddDays(-30) });
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.LastListen,
            FieldType = SmartPlaylistFieldType.Day,
            Operator = op,
            Value = dayValue.ToString()
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedCount, result.Count);
    }

    private static readonly DateTimeOffset FixedNow = new(2026, 4, 15, 12, 0, 0, TimeSpan.Zero);

    private static PlaylistTrackGenerateRepository CreateRepositoryAt(SqliteDatabaseFixture fixture) =>
        new(fixture.Connection, fixture.Connection, NullLogger<PlaylistTrackGenerateRepository>.Instance, new FakeTimeProvider(FixedNow));

    private static PlaylistFilterDto BuildDayBetweenFilter(string? value, string? value2) =>
        new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.LastListen,
            FieldType = SmartPlaylistFieldType.Day,
            Operator = SmartPlaylistOperator.Between,
            Value = value,
            Value2 = value2
        };

    private static Task SetLastListenAsync(SqliteDatabaseFixture fixture, long trackId, double? daysAgo)
    {
        DateTime? lastListen = daysAgo is null ? null : FixedNow.UtcDateTime.AddDays(-daysAgo.Value);

        return fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @lastListen WHERE id = @id", new { lastListen, id = trackId });
    }

    private static async Task PrepareDayRangeAsync(SqliteDatabaseFixture fixture)
    {
        await SetLastListenAsync(fixture, 1, 5);
        await SetLastListenAsync(fixture, 2, 15);
        await SetLastListenAsync(fixture, 3, 30);
    }

    [Fact(DisplayName = "generate_between_day_filter_keeps_only_tracks_inside_the_range")]
    public async Task Generate_BetweenDayFilter_ShouldKeepOnlyTracksInsideTheDayRange()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await PrepareDayRangeAsync(fixture);
        PlaylistFilterDto filter = BuildDayBetweenFilter("10", "20");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal([2L], result.Select(t => t.Id));
    }

    [Fact(DisplayName = "count_between_day_filter_counts_only_tracks_inside_the_range")]
    public async Task CountMatching_BetweenDayFilter_ShouldCountOnlyTracksInsideTheDayRange()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await PrepareDayRangeAsync(fixture);
        PlaylistFilterDto filter = BuildDayBetweenFilter("10", "20");

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));

        // Assert
        Assert.Equal(1, count);
    }

    [Fact(DisplayName = "between_day_filter_gives_the_same_result_when_the_bounds_are_inverted")]
    public async Task Generate_BetweenDayFilter_InvertedBounds_ShouldGiveSameResult()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await PrepareDayRangeAsync(fixture);
        PlaylistFilterDto filter = BuildDayBetweenFilter("20", "10");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal([2L], result.Select(t => t.Id));
    }

    [Fact(DisplayName = "between_day_filter_includes_both_bounds")]
    public async Task Generate_BetweenDayFilter_ShouldIncludeBothBounds()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await SetLastListenAsync(fixture, 1, 10);
        await SetLastListenAsync(fixture, 2, 20);
        await SetLastListenAsync(fixture, 3, 30);
        PlaylistFilterDto filter = BuildDayBetweenFilter("10", "20");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal([1L, 2L], result.Select(t => t.Id).OrderBy(x => x));
    }

    [Fact(DisplayName = "between_day_filter_excludes_tracks_never_listened")]
    public async Task Generate_BetweenDayFilter_ShouldExcludeTracksNeverListened()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await SetLastListenAsync(fixture, 1, 15);
        await SetLastListenAsync(fixture, 2, null);
        await SetLastListenAsync(fixture, 3, null);
        PlaylistFilterDto filter = BuildDayBetweenFilter("10", "20");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal([1L], result.Select(t => t.Id));
    }

    [Theory(DisplayName = "between_day_filter_with_an_invalid_bound_is_ignored_without_error")]
    [InlineData("10", "")]
    [InlineData("10", null)]
    [InlineData("10", "abc")]
    [InlineData("10", "10,5")]
    [InlineData("", "20")]
    public async Task Generate_BetweenDayFilter_InvalidBound_ShouldBeIgnored(string? value, string? value2)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await PrepareDayRangeAsync(fixture);
        PlaylistFilterDto filter = BuildDayBetweenFilter(value, value2);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));
        int count = await repo.CountMatchingAsync(BuildGroup(filter));

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal(3, count);
    }

    [Fact(DisplayName = "between_day_filter_with_a_huge_bound_does_not_throw")]
    public async Task Generate_BetweenDayFilter_HugeBound_ShouldNotThrow()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepositoryAt(fixture);
        await PrepareDayRangeAsync(fixture);
        PlaylistFilterDto filter = BuildDayBetweenFilter("0", "2147483647");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(3, result.Count);
    }

    private static PlaylistFilterDto BuildFilter(SmartPlaylistEntity entity, SmartPlaylistField field, SmartPlaylistFieldType fieldType, SmartPlaylistOperator op, string? value, string? value2 = null) =>
        new()
        {
            Entity = entity,
            Field = field,
            FieldType = fieldType,
            Operator = op,
            Value = value,
            Value2 = value2
        };

    [Fact(DisplayName = "last_listen_older_than_keeps_tracks_never_listened")]
    public async Task LastListenGreaterThan_ShouldKeepTracksNeverListened()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @recent WHERE id = 1", new { recent = DateTime.UtcNow.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @old WHERE id = 2", new { old = DateTime.UtcNow.AddDays(-30) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = NULL WHERE id = 3");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "7");

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, [2L, 3L], filter);
    }

    [Fact(DisplayName = "last_listen_newer_than_excludes_tracks_never_listened")]
    public async Task LastListenLessThan_ShouldExcludeTracksNeverListened()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @recent WHERE id = 1", new { recent = DateTime.UtcNow.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = NULL WHERE id IN (2, 3)");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.LessThan, "7");

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, [1L], filter);
    }

    [Fact(DisplayName = "genre_last_listen_older_than_keeps_genres_never_listened")]
    public async Task GenreLastListenGreaterThan_ShouldKeepGenresNeverListened()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id IN (1, 2)");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 2 WHERE id = 3");
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET lastListen = @recent WHERE id = 1", new { recent = DateTime.UtcNow.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET lastListen = NULL WHERE id = 2");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Genres, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "7");

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, [3L], filter);
    }

    [Fact(DisplayName = "genre_last_listen_older_than_excludes_tracks_without_genre")]
    public async Task GenreLastListenGreaterThan_ShouldExcludeTracksWithoutGenre()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = 1 WHERE id IN (1, 2)");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET genreId = NULL WHERE id = 3");
        await fixture.Connection.ExecuteAsync("UPDATE Genres SET lastListen = NULL WHERE id = 1");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Genres, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "7");

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, [1L, 2L], filter);
    }

    [Fact(DisplayName = "release_date_older_than_excludes_albums_without_release_date")]
    public async Task ReleaseDateGreaterThan_ShouldExcludeAlbumsWithoutReleaseDate()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Albums SET releaseDate = @old WHERE id = 1", new { old = DateTime.UtcNow.AddDays(-3000) });
        await fixture.Connection.ExecuteAsync("UPDATE Albums SET releaseDate = NULL WHERE id = 2");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Albums, SmartPlaylistField.ReleaseDate, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "365");

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, [1L, 2L], filter);
    }

    [Theory(DisplayName = "track_duration_filter_compares_minutes_with_seconds")]
    [InlineData(SmartPlaylistOperator.LessThan, "4", null, new long[] { 1L, 2L })]
    [InlineData(SmartPlaylistOperator.GreaterThan, "3", null, new long[] { 2L, 3L })]
    [InlineData(SmartPlaylistOperator.Between, "4", "5", new long[] { 3L })]
    public async Task TrackDurationFilter_ShouldCompareMinutesWithSeconds(SmartPlaylistOperator op, string value, string? value2, long[] expected)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET duration = 180 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET duration = 200 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET duration = 240 WHERE id = 3");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Tracks, SmartPlaylistField.Duration, SmartPlaylistFieldType.Int, op, value, value2);

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, expected, filter);
    }

    [Fact(DisplayName = "album_duration_filter_compares_minutes_with_seconds")]
    public async Task AlbumDurationFilter_ShouldCompareMinutesWithSeconds()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Albums, SmartPlaylistField.Duration, SmartPlaylistFieldType.Int, SmartPlaylistOperator.LessThan, "50");

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, [3L], filter);
    }

    [Theory(DisplayName = "lossless_filter_matches_lossless_extensions_whatever_their_case")]
    [InlineData(SmartPlaylistOperator.Equals, "true", new long[] { 1L, 3L })]
    [InlineData(SmartPlaylistOperator.Equals, "false", new long[] { 2L })]
    [InlineData(SmartPlaylistOperator.NotEquals, "true", new long[] { 2L })]
    public async Task LosslessFilter_ShouldMatchLosslessExtensions(SmartPlaylistOperator op, string value, long[] expected)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET musicFile = 'D:\\Music\\a.flac' WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET musicFile = 'D:\\Music\\b.flac.mp3' WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET musicFile = 'D:\\Music\\c.WAV' WHERE id = 3");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Tracks, SmartPlaylistField.IsLossless, SmartPlaylistFieldType.Bool, op, value);

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, expected, filter);
    }

    [Theory(DisplayName = "artist_number_filters_read_the_artist_columns")]
    [InlineData(SmartPlaylistField.FormedYear, SmartPlaylistOperator.Between, "1970", "1979", new long[] { 3L })]
    [InlineData(SmartPlaylistField.FormedYear, SmartPlaylistOperator.LessThan, "2000", null, new long[] { 3L })]
    [InlineData(SmartPlaylistField.LiveCount, SmartPlaylistOperator.GreaterThan, "0", null, new long[] { 1L, 2L })]
    public async Task ArtistNumberFilters_ShouldReadArtistColumns(SmartPlaylistField field, SmartPlaylistOperator op, string value, string? value2, long[] expected)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET formedYear = NULL, liveCount = 2 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Artists SET formedYear = 1975, liveCount = 0 WHERE id = 2");
        PlaylistFilterDto filter = BuildFilter(SmartPlaylistEntity.Artists, field, SmartPlaylistFieldType.Int, op, value, value2);

        // Act & Assert
        await AssertGenerateAndCountAsync(fixture, expected, filter);
    }

    [Fact(DisplayName = "Generate should apply between int filter on a numeric range")]
    public async Task Generate_BetweenIntFilter_ShouldFilterRange()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 10 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 50 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 90 WHERE id = 3");
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.Score,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.Between,
            Value = "20",
            Value2 = "60"
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Single(result);
        Assert.Equal(2, result[0].Id);
    }

    [Fact(DisplayName = "Generate should apply between date filter on a date range")]
    public async Task Generate_BetweenDateFilter_ShouldFilterRange()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.CreatDate,
            FieldType = SmartPlaylistFieldType.Date,
            Operator = SmartPlaylistOperator.Between,
            Value = today.AddDays(-1).ToString("yyyy/MM/dd"),
            Value2 = today.AddDays(1).ToString("yyyy/MM/dd")
        };

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(3, result.Count);
    }

    [Theory(DisplayName = "calendar_filter_includes_the_whole_last_day_and_excludes_the_next_one")]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals, "2024", null, new[] { 1, 3 })]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals, "2025", null, new[] { 2 })]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Between, "2025", "2024", new[] { 1, 2, 3 })]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between, "2024/06/15", "2024/12/31", new[] { 1, 3 })]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between, "2024/12/31", "2024/06/15", new[] { 1, 3 })]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.LessThan, "2024/12/31", null, new[] { 3 })]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.GreaterThan, "2024/12/31", null, new[] { 2 })]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Equals, "2024/12/31", null, new[] { 1 })]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.NotEquals, "2024/12/31", null, new[] { 2, 3 })]
    public async Task Generate_CalendarFilter_UsesWholeDays(SmartPlaylistFieldType fieldType, SmartPlaylistOperator op, string value, string? value2, int[] expectedIds)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await SetLastListensAsync(fixture);
        PlaylistFilterDto filter = BuildLastListenFilter(fieldType, op, value, value2);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(expectedIds, result.Select(track => (int)track.Id).Order());
    }

    [Theory(DisplayName = "calendar_filter_with_an_invalid_bound_is_ignored")]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between, "2024/01/01", "oops")]
    [InlineData(SmartPlaylistFieldType.Date, SmartPlaylistOperator.LessThan, "30", null)]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals, "abc", null)]
    [InlineData(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Between, "2024", null)]
    public async Task Generate_CalendarFilter_WithInvalidBound_IsIgnored(SmartPlaylistFieldType fieldType, SmartPlaylistOperator op, string value, string? value2)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await SetLastListensAsync(fixture);
        PlaylistFilterDto filter = BuildLastListenFilter(fieldType, op, value, value2);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(3, result.Count);
    }

    private static async Task SetLastListensAsync(SqliteDatabaseFixture fixture)
    {
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @value WHERE id = 1", new { value = new DateTime(2024, 12, 31, 23, 59, 59) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @value WHERE id = 2", new { value = new DateTime(2025, 1, 1, 0, 0, 1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET lastListen = @value WHERE id = 3", new { value = new DateTime(2024, 6, 15, 12, 0, 0) });
    }

    private static PlaylistFilterDto BuildLastListenFilter(SmartPlaylistFieldType fieldType, SmartPlaylistOperator op, string value, string? value2) =>
        new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.LastListen,
            FieldType = fieldType,
            Operator = op,
            Value = value,
            Value2 = value2
        };

    [Theory(DisplayName = "Generate should support all sort options without error")]
    [InlineData(SmartPlaylistSelectBy.Random)]
    [InlineData(SmartPlaylistSelectBy.Oldest)]
    [InlineData(SmartPlaylistSelectBy.MostPlayed)]
    [InlineData(SmartPlaylistSelectBy.LeastPlayed)]
    [InlineData(SmartPlaylistSelectBy.HighestRated)]
    [InlineData(SmartPlaylistSelectBy.LowestRated)]
    [InlineData(SmartPlaylistSelectBy.MostRecent)]
    [InlineData(SmartPlaylistSelectBy.LeastRecent)]
    public async Task Generate_AllSortOptions_ShouldReturnTracks(SmartPlaylistSelectBy sort)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, sort));

        // Assert
        Assert.Equal(3, result.Count);
    }

    [Fact(DisplayName = "Generate sorted by Oldest should order tracks by creation date ascending")]
    public async Task Generate_SortedByOldest_ShouldOrderByCreatDateAscending()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        DateTime baseDate = DateTime.UtcNow;
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET creatDate = @d WHERE id = 1", new { d = baseDate.AddDays(-3) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET creatDate = @d WHERE id = 2", new { d = baseDate.AddDays(-1) });
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET creatDate = @d WHERE id = 3", new { d = baseDate.AddDays(-2) });

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Oldest));

        // Assert
        Assert.Equal(new long[] { 1, 3, 2 }, result.Select(t => t.Id).ToArray());
    }

    [Fact(DisplayName = "Generate sorted by MostPlayed should order tracks by listen count descending")]
    public async Task Generate_SortedByMostPlayed_ShouldOrderByListenCountDescending()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET listenCount = 5 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET listenCount = 20 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET listenCount = 10 WHERE id = 3");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.MostPlayed));

        // Assert
        Assert.Equal(2, result[0].Id);
        Assert.Equal(3, result[1].Id);
        Assert.Equal(1, result[2].Id);
    }

    [Fact(DisplayName = "Generate sorted by HighestRated should order tracks by score descending")]
    public async Task Generate_SortedByHighestRated_ShouldOrderByScoreDescending()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 30 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 90 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 60 WHERE id = 3");

        // Act
        List<TrackEntity> result = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.HighestRated));

        // Assert
        Assert.Equal(2, result[0].Id);
        Assert.Equal(3, result[1].Id);
        Assert.Equal(1, result[2].Id);
    }

    [Theory(DisplayName = "skip_count_rule_on_albums_or_artists_sums_the_skips_of_their_tracks")]
    [InlineData(SmartPlaylistEntity.Albums)]
    [InlineData(SmartPlaylistEntity.Artists)]
    public async Task SkipCountRule_OnAlbumsOrArtists_ShouldSumTrackSkips(SmartPlaylistEntity entity)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET skipCount = 3 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET skipCount = 4 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET skipCount = 1 WHERE id = 3");
        PlaylistFilterDto filter = new()
        {
            Entity = entity,
            Field = SmartPlaylistField.SkipCount,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.GreaterThan,
            Value = "5"
        };

        // Act
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));
        int count = await repo.CountMatchingAsync(BuildGroup(filter));

        // Assert
        Assert.Equal([1L, 2L], generated.Select(t => t.Id).Order());
        Assert.Equal(2, count);
    }

    [Fact(DisplayName = "between_int_rule_with_reversed_bounds_keeps_the_rows_in_range")]
    public async Task BetweenIntRule_WithReversedBounds_ShouldKeepRowsInRange()
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 10 WHERE id = 1");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 50 WHERE id = 2");
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET score = 90 WHERE id = 3");
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.Score,
            FieldType = SmartPlaylistFieldType.Int,
            Operator = SmartPlaylistOperator.Between,
            Value = "60",
            Value2 = "40"
        };

        // Act
        int count = await repo.CountMatchingAsync(BuildGroup(filter));

        // Assert
        Assert.Equal(1, count);
    }

    [Theory(DisplayName = "contains_rule_treats_like_wildcards_as_literal_characters")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task ContainsRule_ShouldTreatWildcardsAsLiterals(string wildcard)
    {
        // Arrange
        using SqliteDatabaseFixture fixture = new();
        PlaylistTrackGenerateRepository repo = CreateRepository(fixture);
        await fixture.Connection.ExecuteAsync("UPDATE Tracks SET title = @title WHERE id = 1", new { title = $"100{wildcard} live" });
        PlaylistFilterDto filter = new()
        {
            Entity = SmartPlaylistEntity.Tracks,
            Field = SmartPlaylistField.Name,
            FieldType = SmartPlaylistFieldType.String,
            Operator = SmartPlaylistOperator.Contains,
            Value = wildcard
        };

        // Act
        List<TrackEntity> generated = await repo.GenerateAsync(BuildQuery(10, SmartPlaylistSelectBy.Random, filter));

        // Assert
        Assert.Equal(1, Assert.Single(generated).Id);
    }
}