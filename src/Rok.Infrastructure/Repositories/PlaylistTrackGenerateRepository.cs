using System.Globalization;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Shared;
using Rok.Shared.Enums;
using Rok.Shared.Extensions;

namespace Rok.Infrastructure.Repositories;

public class PlaylistTrackGenerateRepository(IDbConnection db, [FromKeyedServices("BackgroundConnection")] IDbConnection backgroundDb, ILogger<PlaylistTrackGenerateRepository> logger, TimeProvider timeProvider) : GenericRepository<TrackEntity>(db, backgroundDb, null, logger, timeProvider), IPlaylistTrackGenerateRepository
{
    private const string FromClause = """
                FROM tracks 
                     LEFT JOIN artists ON artists.Id = tracks.artistId 
                     LEFT JOIN albums ON albums.Id = tracks.albumId 
                     LEFT JOIN genres ON genres.Id = tracks.genreId 
                     LEFT JOIN countries ON countries.Id = artists.countryId 
                """;

    public async Task<List<TrackEntity>> GenerateAsync(GeneratePlaylistTracksRequest request, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        StringBuilder query = new();
        Dictionary<string, object> parameters = [];

        query.Append(GetSelectQuery() + " WHERE 1=1 ");

        PlaylistGroupDto group = request.Group;

        AppendFilterClauses(group, query, parameters);

        HandleSort(group.SortBy, query);

        query.Append($" LIMIT {request.PlaylistTrackCount} ");

        _logger.LogTrace("Query: {Query}", query.ToString());

        List<TrackEntity> rows = (await ExecuteQueryAsync(query.ToString(), kind, parameters)).ToList();

        return rows;
    }

    public Task<int> CountMatchingAsync(PlaylistGroupDto group, RepositoryConnectionKind kind = RepositoryConnectionKind.Foreground)
    {
        StringBuilder query = new();
        Dictionary<string, object> parameters = [];

        query.Append("SELECT COUNT(*) " + FromClause + " WHERE 1=1 ");

        AppendFilterClauses(group, query, parameters);

        _logger.LogTrace("Query: {Query}", query.ToString());

        IDbConnection localConnection = ResolveConnection(kind);

        return localConnection.ExecuteScalarAsync<int>(new CommandDefinition(query.ToString(), parameters));
    }

    private void AppendFilterClauses(PlaylistGroupDto group, StringBuilder query, Dictionary<string, object> parameters)
    {
        HandleNameFilter(group.Filters.Where(c => c.Entity == SmartPlaylistEntity.Tracks && c.Field == SmartPlaylistField.Name && !string.IsNullOrEmpty(c.Value)), query, parameters);
        HandleNameFilter(group.Filters.Where(c => c.Entity == SmartPlaylistEntity.Genres && c.Field == SmartPlaylistField.Name && !string.IsNullOrEmpty(c.Value)), query, parameters);
        HandleNameFilter(group.Filters.Where(c => c.Entity == SmartPlaylistEntity.Artists && c.Field == SmartPlaylistField.Name && !string.IsNullOrEmpty(c.Value)), query, parameters);
        HandleNameFilter(group.Filters.Where(c => c.Entity == SmartPlaylistEntity.Albums && c.Field == SmartPlaylistField.Name && !string.IsNullOrEmpty(c.Value)), query, parameters);
        HandleNameFilter(group.Filters.Where(c => c.Entity == SmartPlaylistEntity.Countries && (c.Field == SmartPlaylistField.Code || c.Field == SmartPlaylistField.Name) && !string.IsNullOrEmpty(c.Value)), query, parameters);

        HandleIntFilter(group.Filters.Where(c => c.FieldType == SmartPlaylistFieldType.Int && c.Operator != SmartPlaylistOperator.Between), query, parameters);
        HandleBoolFilter(group.Filters.Where(c => c.FieldType == SmartPlaylistFieldType.Bool && c.Operator != SmartPlaylistOperator.Between), query, parameters);
        HandleCalendarFilter(group.Filters.Where(c => c.FieldType is SmartPlaylistFieldType.Date or SmartPlaylistFieldType.Year), query, parameters);

        HandleDayFilter(group.Filters.Where(c => c.FieldType == SmartPlaylistFieldType.Day && c.Operator != SmartPlaylistOperator.Between), query, parameters);

        HandleBetweenIntFilter(group.Filters.Where(c => c.FieldType == SmartPlaylistFieldType.Int && c.Operator == SmartPlaylistOperator.Between), query, parameters);
        HandleBetweenDayFilter(group.Filters.Where(c => c.FieldType == SmartPlaylistFieldType.Day && c.Operator == SmartPlaylistOperator.Between), query, parameters);
    }

    private static void HandleNameFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        List<PlaylistFilterDto> inclusions = filters.Where(f => !f.Operator.IsExclusion()).ToList();
        List<PlaylistFilterDto> exclusions = filters.Where(f => f.Operator.IsExclusion()).ToList();

        if (inclusions.Count > 0)
        {
            string groupOp = "";

            query.Append(" AND (");

            foreach (PlaylistFilterDto filter in inclusions)
            {
                query.Append($" {groupOp} {BuildNameCondition(filter, parameters)} ");
                groupOp = " OR ";
            }

            query.Append(" ) ");
        }

        foreach (PlaylistFilterDto filter in exclusions)
        {
            query.Append($" AND {BuildNameCondition(filter, parameters)} ");
        }
    }

    private static string BuildNameCondition(PlaylistFilterDto filter, Dictionary<string, object> parameters)
    {
        string op = "";
        string value = filter.Value!;
        string escape = "";

        switch (filter.Operator)
        {
            case SmartPlaylistOperator.Equals:
                op = "=";
                break;
            case SmartPlaylistOperator.NotEquals:
                op = "!=";
                break;
            case SmartPlaylistOperator.Contains:
                op = "LIKE";
                value = $"%{EscapeLike(value)}%";
                escape = LikeEscapeClause;
                break;
            case SmartPlaylistOperator.NotContains:
                op = "NOT LIKE";
                value = $"%{EscapeLike(value)}%";
                escape = LikeEscapeClause;
                break;
            case SmartPlaylistOperator.StartsWith:
                op = "LIKE";
                value = $"{EscapeLike(value)}%";
                escape = LikeEscapeClause;
                break;
            case SmartPlaylistOperator.EndsWith:
                op = "LIKE";
                value = $"%{EscapeLike(value)}";
                escape = LikeEscapeClause;
                break;
        }

        string parameter = $"param{parameters.Count}";
        parameters.Add(parameter, value);

        string column = ColumnFor(filter);

        if (filter.Operator.IsExclusion())
            return $"({column} IS NULL OR {column} {op} @{parameter}{escape})";

        return $"({column} {op} @{parameter}{escape})";
    }

    /// <summary>Compares a column to a parameter. A "not equal" rule also keeps the rows that have no value: a track without genre is not a Rock track.</summary>
    private static string Comparison(string column, SmartPlaylistOperator filterOperator, string op, string parameter)
    {
        if (filterOperator == SmartPlaylistOperator.NotEquals)
            return $"({column} IS NULL OR {column} {op} @{parameter})";

        return $"{column} {op} @{parameter}";
    }

    private const string LikeEscapeClause = @" ESCAPE '\'";

    private static string EscapeLike(string value) => value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private static readonly string LosslessExpression =
        "(" + string.Join(" OR ", AudioFormats.Lossless.Select(extension => $"tracks.musicFile LIKE '%{extension}'")) + ")";

    /// <summary>SQL expression of a filtered field. Most fields are the column of the same name; a few are stored elsewhere or computed.</summary>
    private static string ColumnFor(PlaylistFilterDto filter) => (filter.Entity, filter.Field) switch
    {
        (SmartPlaylistEntity.Tracks, SmartPlaylistField.Name) => "tracks.title",
        (SmartPlaylistEntity.Tracks, SmartPlaylistField.IsLossless) => LosslessExpression,
        (SmartPlaylistEntity.Albums, SmartPlaylistField.SkipCount) => "COALESCE((SELECT SUM(albumTracks.skipCount) FROM tracks AS albumTracks WHERE albumTracks.albumId = albums.id), 0)",
        (SmartPlaylistEntity.Artists, SmartPlaylistField.SkipCount) => "COALESCE((SELECT SUM(artistTracks.skipCount) FROM tracks AS artistTracks WHERE artistTracks.artistId = artists.id), 0)",
        (SmartPlaylistEntity.Artists, SmartPlaylistField.FormedYear) => "COALESCE(NULLIF(artists.formedYear, 0), NULLIF(artists.bornYear, 0))",
        _ => $"{filter.Entity}.{filter.Field}"
    };

    /// <summary>Factor from the value entered in a rule to the stored unit. Durations are entered in minutes and stored in seconds.</summary>
    private static long ValueScale(PlaylistFilterDto filter) => filter.Field == SmartPlaylistField.Duration ? 60 : 1;

    private static void HandleIntFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        if (!filters.Any())
            return;

        foreach (PlaylistFilterDto filter in filters)
        {
            long value = Convert.ToInt32(filter.Value) * ValueScale(filter);
            string parameter;
            string op = "";

            switch (filter.Operator)
            {
                case SmartPlaylistOperator.GreaterThan:
                    op = ">";
                    break;
                case SmartPlaylistOperator.LessThan:
                    op = "<";
                    break;
                case SmartPlaylistOperator.Equals:
                    op = "=";
                    break;
                case SmartPlaylistOperator.NotEquals:
                    op = "!=";
                    break;
            }

            parameter = $"param{parameters.Count}";
            query.Append($" AND {Comparison(ColumnFor(filter), filter.Operator, op, parameter)} ");
            parameters.Add($"{parameter}", value);
        }
    }

    private static void HandleBetweenIntFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        if (!filters.Any())
            return;

        foreach (PlaylistFilterDto filter in filters)
        {
            long first = Convert.ToInt32(filter.Value) * ValueScale(filter);
            long second = Convert.ToInt32(filter.Value2!) * ValueScale(filter);

            string parameter1;
            string parameter2;
            string op = "BETWEEN";

            parameter1 = $"param{parameters.Count}";
            parameters.Add($"{parameter1}", Math.Min(first, second));

            parameter2 = $"param{parameters.Count}";
            parameters.Add($"{parameter2}", Math.Max(first, second));

            query.Append($" AND {ColumnFor(filter)} {op} @{parameter1} AND @{parameter2} ");
        }
    }

    private static void HandleBoolFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        if (!filters.Any())
            return;

        foreach (PlaylistFilterDto filter in filters)
        {
            bool value = Convert.ToBoolean(filter.Value);
            string parameter;
            string op = "";

            switch (filter.Operator)
            {
                case SmartPlaylistOperator.Equals:
                    op = "=";
                    break;
                case SmartPlaylistOperator.NotEquals:
                    op = "!=";
                    break;
            }

            parameter = $"param{parameters.Count}";
            query.Append($" AND {Comparison(ColumnFor(filter), filter.Operator, op, parameter)} ");
            parameters.Add($"{parameter}", value);
        }
    }

    /// <summary>
    /// Keeps the rows whose date field falls before, after, on or between calendar dates or years.
    /// Stored values carry a time, so each bound is the start of a day and a range ends at the start of the day after it:
    /// the last day of a range is included whatever the time of the row. Bounds are compared with the stored UTC values.
    /// A rule with an invalid bound is ignored and logged.
    /// </summary>
    private void HandleCalendarFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        foreach (PlaylistFilterDto filter in filters)
        {
            if (!TryGetCalendarRange(filter, out DateTime start, out DateTime end))
            {
                _logger.LogWarning("Calendar filter on {Entity}.{Field} ignored: invalid bounds '{Value}' and '{Value2}'", filter.Entity, filter.Field, filter.Value, filter.Value2);
                continue;
            }

            string column = $"{filter.Entity}.{filter.Field}";

            switch (filter.Operator)
            {
                case SmartPlaylistOperator.LessThan:
                    query.Append($" AND {column} < @{AddParameter(parameters, start)} ");
                    break;
                case SmartPlaylistOperator.GreaterThan:
                    query.Append($" AND {column} >= @{AddParameter(parameters, end)} ");
                    break;
                case SmartPlaylistOperator.NotEquals:
                    query.Append($" AND ({column} IS NULL OR {column} < @{AddParameter(parameters, start)} OR {column} >= @{AddParameter(parameters, end)}) ");
                    break;
                default:
                    query.Append($" AND {column} >= @{AddParameter(parameters, start)} AND {column} < @{AddParameter(parameters, end)} ");
                    break;
            }
        }
    }

    private static string AddParameter(Dictionary<string, object> parameters, object value)
    {
        string parameter = $"param{parameters.Count}";
        parameters.Add(parameter, value);

        return parameter;
    }

    /// <summary>Start of the first day and start of the day after the last day a calendar rule covers.</summary>
    private static bool TryGetCalendarRange(PlaylistFilterDto filter, out DateTime start, out DateTime end)
    {
        start = default;
        end = default;

        bool isBetween = filter.Operator == SmartPlaylistOperator.Between;

        if (filter.FieldType == SmartPlaylistFieldType.Year)
        {
            if (!TryReadYear(filter.Value, out int firstYear))
                return false;

            int secondYear = firstYear;

            if (isBetween && !TryReadYear(filter.Value2, out secondYear))
                return false;

            start = new DateTime(Math.Min(firstYear, secondYear), 1, 1);
            end = new DateTime(Math.Max(firstYear, secondYear) + 1, 1, 1);

            return true;
        }

        if (!TryReadDate(filter.Value, out DateOnly firstDate))
            return false;

        DateOnly secondDate = firstDate;

        if (isBetween && !TryReadDate(filter.Value2, out secondDate))
            return false;

        DateOnly last = firstDate > secondDate ? firstDate : secondDate;

        if (last == DateOnly.MaxValue)
            return false;

        start = (firstDate < secondDate ? firstDate : secondDate).ToDateTime(TimeOnly.MinValue);
        end = last.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return true;
    }

    private static bool TryReadYear(string? value, out int year) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out year) && year is >= 1 and <= 9998;

    private static bool TryReadDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, PlaylistFilterDto.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private void HandleDayFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        if (!filters.Any())
            return;

        foreach (PlaylistFilterDto filter in filters)
        {
            int value = Convert.ToInt32(filter.Value);
            DateTime refDate = _timeProvider.GetUtcNow().UtcDateTime.AddDays(-value);
            string parameter;
            string op = "";

            switch (filter.Operator)
            {
                case SmartPlaylistOperator.Equals:
                    op = "=";
                    break;
                case SmartPlaylistOperator.NotEquals:
                    op = "!=";
                    break;
                case SmartPlaylistOperator.LessThan:
                    op = ">";
                    break;
                case SmartPlaylistOperator.GreaterThan:
                    op = "<";
                    break;
            }

            parameter = $"param{parameters.Count}";
            parameters.Add($"{parameter}", refDate);

            if (filter.Field == SmartPlaylistField.LastListen && filter.Operator == SmartPlaylistOperator.GreaterThan)
            {
                query.Append($" AND ({filter.Entity}.{filter.Field} {op} @{parameter} OR ({filter.Entity}.id IS NOT NULL AND {filter.Entity}.{filter.Field} IS NULL)) ");
                continue;
            }

            query.Append($" AND {filter.Entity}.{filter.Field} {op} @{parameter} ");
        }
    }

    /// <summary>
    /// Keeps the rows whose day field lies between two numbers of days ago, both included. The order of the bounds does not matter.
    /// A rule with an invalid bound is ignored and logged, like the engine did before it handled this operator.
    /// </summary>
    private void HandleBetweenDayFilter(IEnumerable<PlaylistFilterDto> filters, StringBuilder query, Dictionary<string, object> parameters)
    {
        foreach (PlaylistFilterDto filter in filters)
        {
            if (!int.TryParse(filter.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int first)
                || !int.TryParse(filter.Value2, NumberStyles.Integer, CultureInfo.InvariantCulture, out int second))
            {
                _logger.LogWarning("Between filter on {Entity}.{Field} ignored: invalid day bounds '{Value}' and '{Value2}'", filter.Entity, filter.Field, filter.Value, filter.Value2);
                continue;
            }

            DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
            DateTime older = DaysAgo(now, Math.Max(first, second));
            DateTime newer = DaysAgo(now, Math.Min(first, second));

            string parameter1 = $"param{parameters.Count}";
            parameters.Add(parameter1, older);

            string parameter2 = $"param{parameters.Count}";
            parameters.Add(parameter2, newer);

            query.Append($" AND {filter.Entity}.{filter.Field} BETWEEN @{parameter1} AND @{parameter2} ");
        }
    }

    private static DateTime DaysAgo(DateTime now, int days)
    {
        try
        {
            return now.AddDays(-days);
        }
        catch (ArgumentOutOfRangeException)
        {
            return days < 0 ? DateTime.MaxValue : DateTime.MinValue;
        }
    }

    private static void HandleSort(SmartPlaylistSelectBy sort, StringBuilder query)
    {
        switch (sort)
        {
            case SmartPlaylistSelectBy.Random:
                query.Append(" ORDER BY RANDOM() ");
                break;
            case SmartPlaylistSelectBy.Newest:
                query.Append(" ORDER BY tracks.creatdate DESC ");
                break;
            case SmartPlaylistSelectBy.Oldest:
                query.Append(" ORDER BY tracks.creatdate ASC ");
                break;
            case SmartPlaylistSelectBy.MostPlayed:
                query.Append(" ORDER BY tracks.listencount DESC, RANDOM() ");
                break;
            case SmartPlaylistSelectBy.LeastPlayed:
                query.Append(" ORDER BY tracks.listencount ASC, RANDOM() ");
                break;
            case SmartPlaylistSelectBy.HighestRated:
                query.Append(" ORDER BY tracks.score DESC, RANDOM() ");
                break;
            case SmartPlaylistSelectBy.LowestRated:
                query.Append(" ORDER BY tracks.score ASC, RANDOM() ");
                break;
            case SmartPlaylistSelectBy.MostRecent:
                query.Append(" ORDER BY tracks.lastlisten DESC ");
                break;
            case SmartPlaylistSelectBy.LeastRecent:
                query.Append(" ORDER BY tracks.lastlisten ASC ");
                break;
            default:
                query.Append(" ORDER BY RANDOM() ");
                break;
        }
    }


    public override string GetSelectQuery(string? whereParam = null)
    {
        string query = $"""
                SELECT tracks.*,
                     albums.name AS albumName, albums.isFavorite AS isAlbumFavorite, albums.isCompilation AS isAlbumCompilation, albums.isLive AS isAlbumLive,
                     albums.replayGainAlbumGain AS replayGainAlbumGain, albums.replayGainAlbumPeak AS replayGainAlbumPeak,
                     artists.name AS artistName, artists.isFavorite AS isArtistFavorite, 
                     genres.name AS genreName, genres.isFavorite AS isGenreFavorite, 
                     countries.code AS countryCode, countries.english AS countryName
                     {FromClause}
                """;

        if (!string.IsNullOrEmpty(whereParam))
            query += $" WHERE tracks.{whereParam} = @{whereParam}";

        return query;
    }
}