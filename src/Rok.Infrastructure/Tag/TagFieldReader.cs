using System.Text.RegularExpressions;
using Rok.Application.Tag;
using Rok.Shared.Extensions;

namespace Rok.Infrastructure.Tag;

/// <summary>
/// Single source of truth for reading the editable tag fields, shared by the import and the tag write verification.
/// </summary>
internal static partial class TagFieldReader
{
    private const char ArtistValueSeparator = '\u001F';

    private const string SplitArtistSeparator = "/";

    private static readonly char[] ComposerSeparators = [';', '/'];

    /// <summary>
    /// Tells which field defines the artist: the performer when the tag has one, otherwise the album artist.
    /// The performer comes first because a compilation carries "Various Artists" in its album artist and the real
    /// artist of each track in its performer. This is the single rule shared by the import, the tag write and its verification.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The field that defines the artist.</returns>
    public static EArtistSource ArtistSource(TagLib.Tag tag)
    {
        return tag.FirstPerformer is null && tag.FirstAlbumArtist is not null ? EArtistSource.AlbumArtist : EArtistSource.Performer;
    }

    /// <summary>
    /// Reads the artist with the normalization the library import applies.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The normalized artist, empty when absent.</returns>
    public static string ReadArtist(TagLib.Tag tag)
    {
        string artist = ArtistSource(tag) == EArtistSource.AlbumArtist
            ? MainArtist(tag.AlbumArtists, tag.Performers)
            : MainArtist(tag.Performers, tag.AlbumArtists);

        return artist.Trim().NormalizeIndexedName();
    }

    /// <summary>
    /// Gives the main artist of an artist field: the values that form its name, without the guest part.
    /// </summary>
    /// <param name="values">Values of the field that defines the artist.</param>
    /// <param name="otherValues">Values of the other artist field.</param>
    /// <returns>The main artist, empty when the field has no value.</returns>
    public static string MainArtist(string[]? values, string[]? otherValues)
    {
        string artist = LeadingArtist(values, otherValues);

        return artist[..GuestStart(artist)];
    }

    /// <summary>
    /// Replaces the main artist of an artist field, keeps its guest part and the values that follow.
    /// This is the write counterpart of <see cref="MainArtist"/>.
    /// </summary>
    /// <param name="values">Current values of the field that defines the artist, possibly empty.</param>
    /// <param name="otherValues">Values of the other artist field.</param>
    /// <param name="artist">New main artist.</param>
    /// <returns>The new values.</returns>
    public static string[] ReplaceMainArtist(string[]? values, string[]? otherValues, string artist)
    {
        if (values is null || values.Length == 0)
            return [artist];

        Range range = ArtistValueRange(values, otherValues);
        string current = string.Join(SplitArtistSeparator, values[range]);
        int end = range.End.GetOffset(values.Length);

        return [.. values[..range.Start], artist + current[GuestStart(current)..], .. values[end..]];
    }

    /// <summary>
    /// Replaces the main artist of a joined artist field, as <see cref="ReplaceMainArtist"/> does.
    /// </summary>
    /// <param name="joined">Values joined by <see cref="JoinArtistValues"/>.</param>
    /// <param name="otherJoined">Values of the other artist field joined by <see cref="JoinArtistValues"/>.</param>
    /// <param name="artist">New main artist.</param>
    /// <returns>The joined new values.</returns>
    public static string ReplaceJoinedMainArtist(string joined, string otherJoined, string artist)
    {
        return JoinArtistValues(ReplaceMainArtist(SplitJoinedValues(joined), SplitJoinedValues(otherJoined), artist));
    }

    /// <summary>
    /// Tells which values of a multi-valued artist field form the artist, the other ones being guests.
    /// TagLib splits an ID3v2.3 artist on "/", so "AC/DC" reads as two values: they are all taken when, joined back
    /// with "/", they give the other artist field. Otherwise the value equal to the other field is taken when there is
    /// one, else the first value.
    /// </summary>
    private static Range ArtistValueRange(string[] values, string[]? otherValues)
    {
        if (values.Length < 2 || otherValues is null || otherValues.Length == 0)
            return ..1;

        bool joinedBack = string.Equals(
            string.Join(SplitArtistSeparator, values),
            string.Join(SplitArtistSeparator, otherValues),
            StringComparison.OrdinalIgnoreCase);

        if (joinedBack)
            return ..;

        int index = otherValues.Length == 1
            ? Array.FindIndex(values, v => string.Equals(v, otherValues[0], StringComparison.OrdinalIgnoreCase))
            : -1;

        return index < 0 ? ..1 : index..(index + 1);
    }

    private static string LeadingArtist(string[]? values, string[]? otherValues)
    {
        if (values is null || values.Length == 0)
            return "";

        return string.Join(SplitArtistSeparator, values[ArtistValueRange(values, otherValues)]);
    }

    private static int GuestStart(string artist)
    {
        Match guest = GuestPattern().Match(artist);

        return guest.Success && guest.Index > 0 ? guest.Index : artist.Length;
    }

    private static string[] SplitJoinedValues(string joined)
    {
        return joined.Length == 0 ? [] : joined.Split(ArtistValueSeparator);
    }

    [GeneratedRegex(@"\s*[(\[]\s*(?:feat\.?|ft\.?|featuring)\s.*$|\s+(?:feat\.?|ft\.?|featuring)\s+\S.*$|\s*;\s*\S.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex GuestPattern();

    /// <summary>
    /// Reads the album with the normalization the library import applies.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The trimmed, normalized album, empty when absent.</returns>
    public static string ReadAlbum(TagLib.Tag tag)
    {
        return (tag.Album?.Trim() ?? "").NormalizeIndexedName();
    }

    /// <summary>
    /// Reads the first genre with the normalization the library import applies.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The trimmed, normalized first genre, empty when absent.</returns>
    public static string ReadGenre(TagLib.Tag tag)
    {
        return (tag.FirstGenre?.Trim() ?? "").NormalizeIndexedName();
    }

    /// <summary>
    /// Reads the year as the library import does.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The year, null when absent or not positive.</returns>
    public static int? ReadYear(TagLib.Tag tag)
    {
        return tag.Year > 0 ? (int)tag.Year : null;
    }

    /// <summary>
    /// Joins artist values into the canonical text kept in a snapshot.
    /// </summary>
    /// <param name="values">Values of an artist field.</param>
    /// <returns>The joined values, empty when none.</returns>
    public static string JoinArtistValues(IEnumerable<string?> values)
    {
        return string.Join(ArtistValueSeparator, values);
    }

    /// <summary>
    /// Replaces the first value of an artist field and keeps the other ones.
    /// </summary>
    /// <param name="values">Current values, possibly empty.</param>
    /// <param name="first">New first value.</param>
    /// <returns>The new values.</returns>
    public static string[] ReplaceFirstArtistValue(string[]? values, string first)
    {
        if (values is null || values.Length == 0)
            return [first];

        string[] result = [.. values];
        result[0] = first;

        return result;
    }

    /// <summary>
    /// Replaces the first value of a joined artist field, as <see cref="ReplaceFirstArtistValue"/> does.
    /// </summary>
    /// <param name="joined">Values joined by <see cref="JoinArtistValues"/>.</param>
    /// <param name="first">New first value.</param>
    /// <returns>The joined new values.</returns>
    public static string ReplaceFirstJoinedArtistValue(string joined, string first)
    {
        return JoinArtistValues(ReplaceFirstArtistValue(SplitJoinedValues(joined), first));
    }

    /// <summary>
    /// Reads the fields with the normalization the library import applies.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The normalized values.</returns>
    public static TagFieldValues Read(TagLib.Tag tag)
    {
        return new TagFieldValues(
            tag.Title?.Trim() ?? "",
            (int)tag.Track,
            tag.Disc > 0 ? (int)tag.Disc : null,
            tag.JoinedComposers?.Trim() ?? "",
            tag.BeatsPerMinute > 0 ? (int)tag.BeatsPerMinute : null)
        {
            Artist = ReadArtist(tag),
            Album = ReadAlbum(tag),
            Genre = ReadGenre(tag),
            Year = ReadYear(tag)
        };
    }

    /// <summary>
    /// Reads the raw fields used to verify a written copy, totals included.
    /// </summary>
    /// <param name="tag">Combined tag of an open file.</param>
    /// <returns>The raw snapshot.</returns>
    public static TagFieldSnapshot ReadRaw(TagLib.Tag tag)
    {
        return new TagFieldSnapshot(
            tag.Title,
            tag.Track,
            tag.TrackCount,
            tag.Disc,
            tag.DiscCount,
            tag.BeatsPerMinute,
            CanonicalComposers(tag.JoinedComposers),
            JoinArtistValues(tag.AlbumArtists),
            JoinArtistValues(tag.Performers),
            ArtistSource(tag),
            tag.Album,
            JoinArtistValues(tag.Genres),
            tag.Year);
    }

    /// <summary>
    /// Reads the compilation flag of a file: ID3v2 TCMP, Xiph COMPILATION or Apple cpil.
    /// Several tags can be present on one file (a FLAC with a stray ID3v2), the flag is set when any of them carries it.
    /// This is the single rule shared by the import, the tag write and its verification.
    /// </summary>
    /// <param name="file">Open file.</param>
    /// <returns>True when a tag of the file marks it as part of a compilation.</returns>
    public static bool ReadCompilationFlag(TagLib.File file)
    {
        return file.GetTag(TagLib.TagTypes.Id3v2, false) is TagLib.Id3v2.Tag { IsCompilation: true }
            || file.GetTag(TagLib.TagTypes.Xiph, false) is TagLib.Ogg.XiphComment { IsCompilation: true }
            || file.GetTag(TagLib.TagTypes.Apple, false) is TagLib.Mpeg4.AppleTag { IsCompilation: true };
    }

    /// <summary>
    /// Reads the normalized fields of a file.
    /// </summary>
    /// <param name="path">File to read.</param>
    /// <param name="mimeType">MIME type used to open the file.</param>
    /// <returns>The normalized values.</returns>
    public static TagFieldValues ReadFile(string path, string mimeType)
    {
        using TagLib.File file = TagLib.File.Create(path, mimeType, TagLib.ReadStyle.Average);

        return Read(file.Tag) with { IsCompilation = ReadCompilationFlag(file) };
    }

    /// <summary>
    /// Puts composers in a canonical form: split on ';' and '/', trimmed, empty parts removed, joined by "; ".
    /// </summary>
    /// <param name="composers">Composers as joined by TagLib.</param>
    /// <returns>The canonical form, empty when none.</returns>
    public static string CanonicalComposers(string? composers)
    {
        if (string.IsNullOrWhiteSpace(composers))
            return "";

        return string.Join(
            "; ",
            composers.Split(ComposerSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}