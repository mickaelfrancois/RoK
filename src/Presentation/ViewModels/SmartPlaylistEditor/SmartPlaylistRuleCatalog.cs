using System.Globalization;

namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>Fields, comparisons and value kinds the smart playlist editor offers. Stateless.</summary>
public sealed class SmartPlaylistRuleCatalog
{
    private const string DefaultStars = "3";
    /// <summary>Days stored in a new relative date rule.</summary>
    public const string DefaultDays = "30";
    private const int MinYear = 1;
    private const int MaxYear = 9998;

    private static readonly SmartPlaylistOperator[] StarsOperators =
    [
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.LessThan
    ];

    private static readonly SmartPlaylistOperator[] NumberOperators =
    [
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.NotEquals,
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] MinutesOperators =
    [
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistOperator[] DayOperators =
    [
        SmartPlaylistOperator.LessThan,
        SmartPlaylistOperator.GreaterThan,
        SmartPlaylistOperator.Between
    ];

    private static readonly SmartPlaylistComparison[] CalendarComparisons =
    [
        new(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Equals),
        new(SmartPlaylistFieldType.Year, SmartPlaylistOperator.Between),
        new(SmartPlaylistFieldType.Date, SmartPlaylistOperator.LessThan),
        new(SmartPlaylistFieldType.Date, SmartPlaylistOperator.GreaterThan),
        new(SmartPlaylistFieldType.Date, SmartPlaylistOperator.Between)
    ];

    private static readonly SmartPlaylistOperator[] YesNoOperators = [SmartPlaylistOperator.Equals];

    private static readonly SmartPlaylistOperator[] NameOperators =
    [
        SmartPlaylistOperator.Equals,
        SmartPlaylistOperator.Contains,
        SmartPlaylistOperator.StartsWith,
        SmartPlaylistOperator.EndsWith,
        SmartPlaylistOperator.NotEquals,
        SmartPlaylistOperator.NotContains
    ];

    private readonly List<SmartPlaylistFieldDefinition> _fields =
    [
        Stars(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score),
        Number(SmartPlaylistEntity.Tracks, SmartPlaylistField.ListenCount),
        Day(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen),
        Day(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate),
        YesNo(SmartPlaylistEntity.Tracks, SmartPlaylistField.IsLive),
        Number(SmartPlaylistEntity.Tracks, SmartPlaylistField.SkipCount),
        Minutes(SmartPlaylistEntity.Tracks),
        Number(SmartPlaylistEntity.Tracks, SmartPlaylistField.Bitrate),
        YesNo(SmartPlaylistEntity.Tracks, SmartPlaylistField.IsLossless),
        Name(SmartPlaylistEntity.Tracks),

        Name(SmartPlaylistEntity.Albums),
        Number(SmartPlaylistEntity.Albums, SmartPlaylistField.Year),
        Minutes(SmartPlaylistEntity.Albums),
        YesNo(SmartPlaylistEntity.Albums, SmartPlaylistField.IsFavorite),
        Number(SmartPlaylistEntity.Albums, SmartPlaylistField.ListenCount),
        Day(SmartPlaylistEntity.Albums, SmartPlaylistField.LastListen),
        Day(SmartPlaylistEntity.Albums, SmartPlaylistField.CreatDate),
        Day(SmartPlaylistEntity.Albums, SmartPlaylistField.ReleaseDate),
        Number(SmartPlaylistEntity.Albums, SmartPlaylistField.TrackCount),
        YesNo(SmartPlaylistEntity.Albums, SmartPlaylistField.IsBestof),
        YesNo(SmartPlaylistEntity.Albums, SmartPlaylistField.IsCompilation),
        YesNo(SmartPlaylistEntity.Albums, SmartPlaylistField.IsLive),
        Number(SmartPlaylistEntity.Albums, SmartPlaylistField.SkipCount),

        Name(SmartPlaylistEntity.Artists),
        YesNo(SmartPlaylistEntity.Artists, SmartPlaylistField.IsFavorite),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.ListenCount),
        Day(SmartPlaylistEntity.Artists, SmartPlaylistField.LastListen),
        Day(SmartPlaylistEntity.Artists, SmartPlaylistField.CreatDate),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.TrackCount),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.AlbumCount),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.BestofCount),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.CompilationCount),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.LiveCount),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.FormedYear),
        Number(SmartPlaylistEntity.Artists, SmartPlaylistField.SkipCount),

        Name(SmartPlaylistEntity.Genres),
        YesNo(SmartPlaylistEntity.Genres, SmartPlaylistField.IsFavorite),
        Number(SmartPlaylistEntity.Genres, SmartPlaylistField.ListenCount),
        Day(SmartPlaylistEntity.Genres, SmartPlaylistField.LastListen),
        Number(SmartPlaylistEntity.Genres, SmartPlaylistField.TrackCount),
        Number(SmartPlaylistEntity.Genres, SmartPlaylistField.AlbumCount),
        Number(SmartPlaylistEntity.Genres, SmartPlaylistField.ArtistCount),
        Number(SmartPlaylistEntity.Genres, SmartPlaylistField.BestofCount),
        Number(SmartPlaylistEntity.Genres, SmartPlaylistField.CompilationCount),

        Name(SmartPlaylistEntity.Countries)
    ];

    /// <summary>Every offered field, ordered by how often it is used.</summary>
    public IReadOnlyList<SmartPlaylistFieldDefinition> Fields => _fields;

    /// <summary>Entities in display order.</summary>
    public IReadOnlyList<SmartPlaylistEntity> Entities { get; } =
    [
        SmartPlaylistEntity.Tracks,
        SmartPlaylistEntity.Albums,
        SmartPlaylistEntity.Artists,
        SmartPlaylistEntity.Genres,
        SmartPlaylistEntity.Countries
    ];

    /// <summary>Fields offered for an entity, most used first.</summary>
    /// <param name="entity">Entity to list.</param>
    /// <returns>The field definitions.</returns>
    public IReadOnlyList<SmartPlaylistFieldDefinition> GetFields(SmartPlaylistEntity entity) =>
        [.. _fields.Where(definition => definition.Entity == entity)];

    /// <summary>Finds the definition of a field, if the catalog offers it.</summary>
    /// <param name="entity">Entity of the field.</param>
    /// <param name="field">Field to find.</param>
    /// <returns>The definition, or null for a field the editor no longer offers.</returns>
    public SmartPlaylistFieldDefinition? Find(SmartPlaylistEntity entity, SmartPlaylistField field) =>
        _fields.FirstOrDefault(definition => definition.Entity == entity && definition.Field == field);

    /// <summary>Builds a new rule on a field, with its first comparison and a usable default value when one exists.</summary>
    /// <param name="definition">Field definition.</param>
    /// <returns>The new rule.</returns>
    public SmartPlaylistRule CreateRule(SmartPlaylistFieldDefinition definition)
    {
        SmartPlaylistOperator op = definition.Operators[0];

        return new SmartPlaylistRule
        {
            Entity = definition.Entity,
            Field = definition.Field,
            FieldType = definition.FieldType,
            Operator = op,
            Value = definition.ValueKindFor(op) switch
            {
                SmartPlaylistValueKind.YesNo => "true",
                SmartPlaylistValueKind.Stars => DefaultStars,
                SmartPlaylistValueKind.RelativeDuration => DefaultDays,
                _ => null
            }
        };
    }

    /// <summary>Tells whether a rule can be sent to the engine. The engine fails on an empty number or date.</summary>
    /// <param name="rule">Rule to check.</param>
    /// <returns>True when the rule has all the values it needs.</returns>
    public bool IsComplete(SmartPlaylistRule rule)
    {
        SmartPlaylistFieldDefinition? definition = Find(rule.Entity, rule.Field);

        if (definition is null)
            return true;

        bool isBetween = rule.Operator == SmartPlaylistOperator.Between;

        return definition.ValueKindFor(rule.FieldType, rule.Operator) switch
        {
            SmartPlaylistValueKind.Tokens => rule.IsTokenRule,
            SmartPlaylistValueKind.Text => !string.IsNullOrWhiteSpace(rule.Value),
            SmartPlaylistValueKind.YesNo => bool.TryParse(rule.Value, out _),
            SmartPlaylistValueKind.Year => IsYear(rule.Value) && (!isBetween || IsYear(rule.Value2)),
            SmartPlaylistValueKind.CalendarDate => TryReadDate(rule.Value, out _) && (!isBetween || TryReadDate(rule.Value2, out _)),
            _ => IsWholeNumber(rule.Value) && (rule.Operator != SmartPlaylistOperator.Between || IsWholeNumber(rule.Value2))
        };
    }

    /// <summary>Stars shown for a stored score. "At least N" is stored as "greater than N-1".</summary>
    /// <param name="op">Comparison of the rule.</param>
    /// <param name="stored">Stored score.</param>
    /// <returns>Number of stars to display.</returns>
    public static int ToDisplayStars(SmartPlaylistOperator op, int stored) =>
        op == SmartPlaylistOperator.GreaterThan ? stored + 1 : stored;

    /// <summary>Score to store for a number of stars chosen by the user.</summary>
    /// <param name="op">Comparison of the rule.</param>
    /// <param name="stars">Stars chosen.</param>
    /// <returns>Score to write in the filter.</returns>
    public static int ToStoredScore(SmartPlaylistOperator op, int stars) =>
        op == SmartPlaylistOperator.GreaterThan ? stars - 1 : stars;

    /// <summary>Reads a calendar date stored in a filter.</summary>
    /// <param name="value">Stored value.</param>
    /// <param name="date">The date read.</param>
    /// <returns>True when the value is a date in the stored format.</returns>
    public static bool TryReadDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, PlaylistFilterDto.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>Writes a calendar date in the format stored in a filter.</summary>
    /// <param name="date">Date to store.</param>
    /// <returns>The stored value.</returns>
    public static string ToStoredDate(DateOnly date) => date.ToString(PlaylistFilterDto.DateFormat, CultureInfo.InvariantCulture);

    private static bool IsWholeNumber(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

    private static bool IsYear(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year) && year is >= MinYear and <= MaxYear;

    private static SmartPlaylistFieldDefinition Stars(SmartPlaylistEntity entity, SmartPlaylistField field) =>
        new(entity, field, SmartPlaylistFieldType.Int, SmartPlaylistValueKind.Stars, StarsOperators);

    private static SmartPlaylistFieldDefinition Number(SmartPlaylistEntity entity, SmartPlaylistField field) =>
        new(entity, field, SmartPlaylistFieldType.Int, SmartPlaylistValueKind.Number, NumberOperators);

    private static SmartPlaylistFieldDefinition Minutes(SmartPlaylistEntity entity) =>
        new(entity, SmartPlaylistField.Duration, SmartPlaylistFieldType.Int, SmartPlaylistValueKind.Number, MinutesOperators);

    private static SmartPlaylistFieldDefinition Day(SmartPlaylistEntity entity, SmartPlaylistField field) =>
        new(entity, field, SmartPlaylistFieldType.Day, SmartPlaylistValueKind.RelativeDuration, DayOperators)
        {
            ExtraComparisons = CalendarComparisons
        };

    private static SmartPlaylistFieldDefinition YesNo(SmartPlaylistEntity entity, SmartPlaylistField field) =>
        new(entity, field, SmartPlaylistFieldType.Bool, SmartPlaylistValueKind.YesNo, YesNoOperators);

    private static SmartPlaylistFieldDefinition Name(SmartPlaylistEntity entity) =>
        new(entity, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistValueKind.Text, NameOperators);
}