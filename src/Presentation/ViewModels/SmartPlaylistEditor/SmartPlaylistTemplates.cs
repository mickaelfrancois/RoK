namespace Rok.ViewModels.SmartPlaylistEditor;

/// <summary>The starting points offered when creating a smart playlist.</summary>
public sealed class SmartPlaylistTemplates
{
    private const int DefaultTrackMaximum = 50;

    /// <summary>The templates, then "Start from scratch".</summary>
    public IReadOnlyList<SmartPlaylistTemplate> All { get; } =
    [
        Create(SmartPlaylistTemplateId.TopRated, SmartPlaylistSelectBy.Random,
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "3")),
        Create(SmartPlaylistTemplateId.Recent, SmartPlaylistSelectBy.Newest,
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.CreatDate, SmartPlaylistFieldType.Day, SmartPlaylistOperator.LessThan, "30")),
        Create(SmartPlaylistTemplateId.Rediscover, SmartPlaylistSelectBy.Random,
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "0"),
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.GreaterThan, "365")),
        Create(SmartPlaylistTemplateId.NeverPlayed, SmartPlaylistSelectBy.Random,
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.ListenCount, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Equals, "0")),
        Create(SmartPlaylistTemplateId.MostPlayed, SmartPlaylistSelectBy.MostPlayed),
        Create(SmartPlaylistTemplateId.GenreEra, SmartPlaylistSelectBy.Random,
            Rule(SmartPlaylistEntity.Genres, SmartPlaylistField.Name, SmartPlaylistFieldType.String, SmartPlaylistOperator.Equals, null),
            Rule(SmartPlaylistEntity.Albums, SmartPlaylistField.Year, SmartPlaylistFieldType.Int, SmartPlaylistOperator.Between, null)),
        Create(SmartPlaylistTemplateId.HiddenGems, SmartPlaylistSelectBy.LeastPlayed,
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.Score, SmartPlaylistFieldType.Int, SmartPlaylistOperator.GreaterThan, "3"),
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.ListenCount, SmartPlaylistFieldType.Int, SmartPlaylistOperator.LessThan, "3")),
        Create(SmartPlaylistTemplateId.OnRepeat, SmartPlaylistSelectBy.MostPlayed,
            Rule(SmartPlaylistEntity.Tracks, SmartPlaylistField.LastListen, SmartPlaylistFieldType.Day, SmartPlaylistOperator.LessThan, "30")),
        Create(SmartPlaylistTemplateId.FavoriteArtists, SmartPlaylistSelectBy.Random,
            Rule(SmartPlaylistEntity.Artists, SmartPlaylistField.IsFavorite, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "true")),
        Create(SmartPlaylistTemplateId.Live, SmartPlaylistSelectBy.Random,
            Rule(SmartPlaylistEntity.Albums, SmartPlaylistField.IsLive, SmartPlaylistFieldType.Bool, SmartPlaylistOperator.Equals, "true")),
        Create(SmartPlaylistTemplateId.Blank, SmartPlaylistSelectBy.Random)
    ];

    /// <summary>Finds a template by identity.</summary>
    /// <param name="id">Template identity.</param>
    /// <returns>The template.</returns>
    public SmartPlaylistTemplate Get(SmartPlaylistTemplateId id) => All.First(template => template.Id == id);

    private static SmartPlaylistTemplate Create(SmartPlaylistTemplateId id, SmartPlaylistSelectBy sortBy, params SmartPlaylistRule[] rules) =>
        new(id, DefaultTrackMaximum, new SmartPlaylistSelection(string.Empty, 0, DefaultTrackMaximum, sortBy, rules));

    private static SmartPlaylistRule Rule(
        SmartPlaylistEntity entity,
        SmartPlaylistField field,
        SmartPlaylistFieldType fieldType,
        SmartPlaylistOperator op,
        string? value) => new()
        {
            Entity = entity,
            Field = field,
            FieldType = fieldType,
            Operator = op,
            Value = value
        };
}