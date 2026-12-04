using Rok.Application.Features.Artists.Merge;

namespace Rok.Services;

/// <summary>One artist of the merge dialog, with which of its values the merge keeps.</summary>
/// <param name="Card">The artist as shown side by side.</param>
/// <param name="IsKept">Whether this artist is the one that stays.</param>
/// <param name="NameSurvives">Whether the name of this artist stays.</param>
/// <param name="StyleSurvives">Whether the genre of this artist stays.</param>
/// <param name="CountrySurvives">Whether the country of this artist stays.</param>
/// <param name="FormedYearSurvives">Whether the year this artist was formed stays.</param>
/// <param name="LifeYearsSurvive">Whether the birth or the death year of this artist stays.</param>
/// <param name="BiographySurvives">Whether the biography of this artist stays.</param>
/// <param name="MusicBrainzIdSurvives">Whether the MusicBrainz id of this artist stays.</param>
/// <param name="PictureSurvives">Whether the picture of this artist stays.</param>
public sealed record ArtistMergeColumn(
    ArtistMergeCard Card,
    bool IsKept,
    bool NameSurvives,
    bool StyleSurvives,
    bool CountrySurvives,
    bool FormedYearSurvives,
    bool LifeYearsSurvive,
    bool BiographySurvives,
    bool MusicBrainzIdSurvives,
    bool PictureSurvives);