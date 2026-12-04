using System.Globalization;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;

namespace Rok.Services;

/// <summary>Builds the texts of the artist merge screens from the resource strings.</summary>
public static class ArtistMergeTexts
{
    private const int MaxTitles = 3;

    /// <summary>Gives the sentence shown when a rename collides with an existing artist.</summary>
    /// <param name="collision">The existing artist.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The sentence.</returns>
    public static string CollisionIntro(ArtistRenameCollision collision, Func<string, string> localize)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(ArtistMergeTextKeys.Collision), collision.Name, collision.AlbumCount, collision.TrackCount);
    }

    /// <summary>Gives the line "merged artist into kept artist".</summary>
    /// <param name="preview">What the merge would do.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The line.</returns>
    public static string Summary(ArtistMergePreview preview, Func<string, string> localize)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(ArtistMergeTextKeys.Summary), preview.SourceName, preview.TargetName);
    }

    /// <summary>Gives the line that counts the files and albums concerned.</summary>
    /// <param name="preview">What the merge would do.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The line.</returns>
    public static string Counts(ArtistMergePreview preview, Func<string, string> localize)
    {
        string files = Quantity(preview.FileCount, ArtistMergeTextKeys.FilesOne, ArtistMergeTextKeys.FilesMany, localize);
        string albums = Quantity(preview.AlbumCount, ArtistMergeTextKeys.AlbumsOne, ArtistMergeTextKeys.AlbumsMany, localize);
        string key = preview.FileCount == 1 ? ArtistMergeTextKeys.CountsOne : ArtistMergeTextKeys.Counts;

        return string.Format(CultureInfo.CurrentCulture, localize(key), files, albums);
    }

    /// <summary>Gives the name of an album whose files are rewritten.</summary>
    /// <param name="album">The album.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The name, or the text of the files without album.</returns>
    public static string UpdatedAlbumName(ArtistMergeUpdatedAlbum album, Func<string, string> localize)
    {
        return album.Name ?? localize(ArtistMergeTextKeys.NoAlbum);
    }

    /// <summary>Gives the number of rewritten files of an album.</summary>
    /// <param name="album">The album.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The number, with its unit.</returns>
    public static string UpdatedAlbumTracks(ArtistMergeUpdatedAlbum album, Func<string, string> localize)
    {
        return Quantity(album.TrackCount, ArtistMergeTextKeys.TracksOne, ArtistMergeTextKeys.TracksMany, localize);
    }

    /// <summary>Lists the smart playlists whose result can change, one line each.</summary>
    /// <param name="preview">What the merge would do.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The lines.</returns>
    public static IReadOnlyList<string> PlaylistLines(ArtistMergePreview preview, Func<string, string> localize)
    {
        string rewritten = localize(ArtistMergeTextKeys.PlaylistRewritten);

        return [.. preview.Playlists.Select(playlist => playlist.IsRewritten ? $"{playlist.Name} ({rewritten})" : playlist.Name)];
    }

    /// <summary>Gives the message of a refused request, the generic one when the code is unknown or has no text.</summary>
    /// <param name="errorCode">The error code of the request.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The message.</returns>
    public static string ErrorMessage(string? errorCode, Func<string, string> localize)
    {
        string message = localize(ArtistMergeTextKeys.Error(errorCode));

        return string.IsNullOrEmpty(message) ? localize(ArtistMergeTextKeys.GenericError) : message;
    }

    /// <summary>Gives the line that counts the tracks and albums of one artist.</summary>
    /// <param name="card">The artist.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The line.</returns>
    public static string CardCounts(ArtistMergeCard card, Func<string, string> localize)
    {
        string tracks = Quantity(card.TrackCount, ArtistMergeTextKeys.TracksOne, ArtistMergeTextKeys.TracksMany, localize);
        string albums = Quantity(card.AlbumCount, ArtistMergeTextKeys.AlbumsOne, ArtistMergeTextKeys.AlbumsMany, localize);

        return $"{tracks} · {albums}";
    }

    private static string Quantity(int count, string oneKey, string manyKey, Func<string, string> localize)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(count == 1 ? oneKey : manyKey), count);
    }

    /// <summary>Gives the year the band was formed.</summary>
    /// <param name="card">The artist.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The line, null when the year is unknown.</returns>
    public static string? FormedYear(ArtistMergeCard card, Func<string, string> localize)
    {
        return card.FormedYear.HasValue
            ? string.Format(CultureInfo.CurrentCulture, localize(ArtistMergeTextKeys.FormedYear), card.FormedYear.Value)
            : null;
    }

    /// <summary>Gives the birth and death years of the artist.</summary>
    /// <param name="card">The artist.</param>
    /// <returns>The line, null when neither year is known.</returns>
    public static string? LifeYears(ArtistMergeCard card)
    {
        if (!card.BornYear.HasValue && !card.DiedYear.HasValue)
            return null;

        string born = card.BornYear?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        string died = card.DiedYear?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

        return $"{born} – {died}".Trim();
    }

    /// <summary>Gives the line that shows the official name of an artist.</summary>
    /// <param name="officialName">The official name.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The line.</returns>
    public static string OfficialName(string officialName, Func<string, string> localize)
    {
        return string.Format(CultureInfo.CurrentCulture, localize(ArtistMergeTextKeys.OfficialName), officialName);
    }

    /// <summary>Gives the sentence that tells why the two artists look like the same one.</summary>
    /// <param name="evidence">What hints that the two artists are the same one.</param>
    /// <param name="localize">Gives a resource string from its key.</param>
    /// <returns>The sentence, null when nothing hints it.</returns>
    public static string? Evidence(ArtistMergeEvidence evidence, Func<string, string> localize)
    {
        switch (evidence.Likeness)
        {
            case EArtistMergeLikeness.Probable:
                string titles = string.Join(", ", evidence.CommonTitles.Take(MaxTitles).Select(title => $"{title.Title} ({Duration(title.SourceDuration)} / {Duration(title.TargetDuration)})"));

                return evidence.CommonTitles.Count == 1
                    ? string.Format(CultureInfo.CurrentCulture, localize(ArtistMergeTextKeys.EvidenceProbableOne), titles)
                    : string.Format(CultureInfo.CurrentCulture, localize(ArtistMergeTextKeys.EvidenceProbableMany), evidence.CommonTitles.Count, titles);

            case EArtistMergeLikeness.Possible:
                return localize(ArtistMergeTextKeys.EvidencePossible);

            default:
                return null;
        }
    }

    private static string Duration(long seconds)
    {
        TimeSpan duration = TimeSpan.FromSeconds(Math.Max(seconds, 0));

        return string.Create(CultureInfo.InvariantCulture, $"{(int)duration.TotalMinutes}:{duration.Seconds:00}");
    }
}