using Rok.Application.Features.Artists.Merge;

namespace Rok.Services;

/// <summary>Decides, row by row, which value of the two artists the merge keeps, the same way the merge does.</summary>
public static class ArtistMergeComparison
{
    /// <summary>Builds the two columns of the dialog. The first artist stays on the left whatever artist is kept.</summary>
    /// <param name="preview">What the merge would do.</param>
    /// <param name="firstId">Id of the artist shown on the left.</param>
    /// <param name="firstHasPicture">Whether the artist shown on the left has a picture.</param>
    /// <param name="secondHasPicture">Whether the artist shown on the right has a picture.</param>
    /// <returns>The left column and the right column.</returns>
    public static (ArtistMergeColumn First, ArtistMergeColumn Second) Columns(ArtistMergePreview preview, long firstId, bool firstHasPicture, bool secondHasPicture)
    {
        bool isFirstKept = preview.TargetCard.Id == firstId;
        ArtistMergeCard first = isFirstKept ? preview.TargetCard : preview.SourceCard;
        ArtistMergeCard second = isFirstKept ? preview.SourceCard : preview.TargetCard;

        return (
            Column(first, second, isFirstKept, firstHasPicture, secondHasPicture),
            Column(second, first, !isFirstKept, secondHasPicture, firstHasPicture));
    }

    /// <summary>Tells whether the value of one artist stays: the kept artist's value when it has one, else the merged artist's.</summary>
    /// <param name="isKept">Whether the value belongs to the kept artist.</param>
    /// <param name="hasValue">Whether this artist has the value.</param>
    /// <param name="otherHasValue">Whether the other artist has the value.</param>
    /// <returns>True when the merge keeps this artist's value.</returns>
    public static bool Survives(bool isKept, bool hasValue, bool otherHasValue)
    {
        if (!hasValue)
            return false;

        return isKept || !otherHasValue;
    }

    /// <summary>Tells whether the official name of an artist differs from its name in the library, ignoring case.</summary>
    /// <param name="name">Name of the artist in the library.</param>
    /// <param name="officialName">Official name of the artist, null when unknown.</param>
    /// <returns>True when the official name is known and differs.</returns>
    public static bool OfficialNameDiffers(string name, string? officialName)
    {
        if (string.IsNullOrWhiteSpace(officialName))
            return false;

        return !string.Equals(name.Trim(), officialName.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tells which artist to keep so that the name the biographies write stays, when the merge would drop it.
    /// </summary>
    /// <param name="preview">What the merge would do.</param>
    /// <param name="firstId">Id of the artist shown on the left.</param>
    /// <returns>True to keep the left artist, false to keep the right one, null when the kept artist already is the named one or none is named.</returns>
    public static bool? KeepFirstFromBiography(ArtistMergePreview preview, long firstId)
    {
        if (preview.BiographyNamedArtistId != preview.SourceId)
            return null;

        return preview.SourceId == firstId;
    }

    private static ArtistMergeColumn Column(ArtistMergeCard own, ArtistMergeCard other, bool isKept, bool hasPicture, bool otherHasPicture)
    {
        bool lifeYearsSurvive = Survives(isKept, own.BornYear.HasValue, other.BornYear.HasValue)
            || Survives(isKept, own.DiedYear.HasValue, other.DiedYear.HasValue);

        return new ArtistMergeColumn(
            own,
            isKept,
            isKept,
            Survives(isKept, HasText(own.Style), HasText(other.Style)),
            Survives(isKept, HasText(own.Country), HasText(other.Country)),
            Survives(isKept, own.FormedYear.HasValue, other.FormedYear.HasValue),
            lifeYearsSurvive,
            Survives(isKept, HasText(own.Biography), HasText(other.Biography)),
            Survives(isKept, HasText(own.MusicBrainzId), HasText(other.MusicBrainzId)),
            Survives(isKept, hasPicture, otherHasPicture));
    }

    private static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);
}