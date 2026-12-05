using Rok.Shared.Extensions;

namespace Rok.MetadataTool;

/// <summary>One audio file of a ripped album, as its tag reads.</summary>
/// <param name="Path">Full path of the ripped file.</param>
/// <param name="Title">Title tag.</param>
/// <param name="TrackNumber">Track number tag.</param>
/// <param name="DurationSeconds">Audio duration.</param>
/// <param name="Bitrate">Audio bitrate in bit/s.</param>
/// <param name="Artist">Artist as Rok reads it.</param>
/// <param name="Album">Album tag.</param>
internal sealed record RipFile(string Path, string Title, int? TrackNumber, int DurationSeconds, int Bitrate, string Artist, string Album);

/// <summary>One track of the library, as the database holds it.</summary>
/// <param name="Id">Track identifier.</param>
/// <param name="Title">Title in the database.</param>
/// <param name="TrackNumber">Track number in the database.</param>
/// <param name="DurationSeconds">Duration in the database.</param>
/// <param name="Bitrate">Bitrate in bit/s.</param>
/// <param name="MusicFile">Full path of the file, verbatim.</param>
/// <param name="ArtistName">Name of the track artist, verbatim.</param>
/// <param name="GenreName">Name of the track genre, verbatim; <c>null</c> when the track has none.</param>
internal sealed record LibraryTrack(long Id, string Title, int? TrackNumber, long DurationSeconds, long Bitrate, string MusicFile, string ArtistName, string? GenreName);

/// <summary>One album of the library with its tracks.</summary>
/// <param name="Id">Album identifier.</param>
/// <param name="Name">Album name in the database.</param>
/// <param name="ArtistName">Name of the album artist, verbatim.</param>
/// <param name="GenreName">Name of the album genre, verbatim; <c>null</c> when the album has none.</param>
/// <param name="ArtistRenamePending">Whether an artist rename of this album is still in progress in Rok.</param>
/// <param name="Tracks">Tracks of the album.</param>
internal sealed record LibraryAlbum(long Id, string Name, string ArtistName, string? GenreName, bool ArtistRenamePending, IReadOnlyList<LibraryTrack> Tracks);

/// <summary>A ripped file that replaces a library track.</summary>
/// <param name="Rip">The new file.</param>
/// <param name="Track">The track it replaces.</param>
/// <param name="Destination">Final path of the new file in the library folder.</param>
/// <param name="TitleScore">Title similarity, from 0 to 1.</param>
/// <param name="IsLowerQuality">Whether the new file has a lower bitrate than the old one.</param>
internal sealed record TrackReplacement(RipFile Rip, LibraryTrack Track, string Destination, double TitleScore, bool IsLowerQuality);

/// <summary>A ripped file without a matching track: it is added to the album.</summary>
/// <param name="Rip">The new file.</param>
/// <param name="Destination">Final path of the new file in the library folder.</param>
internal sealed record TrackAddition(RipFile Rip, string Destination);

/// <summary>Everything a replacement of one album would do. Nothing is applied when <see cref="Blockers"/> is not empty.</summary>
/// <param name="RipFolder">Folder of the ripped album.</param>
/// <param name="Album">Library album, <c>null</c> when none matches.</param>
/// <param name="TargetFolder">Library folder of the album.</param>
/// <param name="NewAlbumName">Album name after the replacement (the rip's album tag).</param>
/// <param name="Replacements">Tracks whose file is replaced.</param>
/// <param name="Additions">Ripped files added to the album.</param>
/// <param name="KeptTracks">Library tracks left as they are.</param>
/// <param name="SkippedLowerQuality">Pairings left out because the new file has a lower bitrate.</param>
/// <param name="Blockers">Reasons why the album cannot be replaced.</param>
internal sealed record ReplaceAlbumPlan(
    string RipFolder,
    LibraryAlbum? Album,
    string TargetFolder,
    string NewAlbumName,
    IReadOnlyList<TrackReplacement> Replacements,
    IReadOnlyList<TrackAddition> Additions,
    IReadOnlyList<LibraryTrack> KeptTracks,
    IReadOnlyList<TrackReplacement> SkippedLowerQuality,
    IReadOnlyList<string> Blockers)
{
    /// <summary>Whether the library album name changes beyond letter case, so the kept files need the new album tag.</summary>
    public bool AlbumKeyChanges => Album is not null && Album.Name.ToIndexKey() != NewAlbumName.ToIndexKey();

    /// <summary>Whether the rip names the album differently from the library, so the user must choose the name to keep.</summary>
    public bool AlbumNameDiffers => Album is not null && !string.Equals(Album.Name, RipAlbumName, StringComparison.Ordinal);

    /// <summary>Album name the rip carries.</summary>
    public string RipAlbumName { get; init; } = NewAlbumName;

    /// <summary>The same plan with the album name the user chose; the ripped files then get this name in their tag.</summary>
    public ReplaceAlbumPlan WithAlbumName(string name) => this with { NewAlbumName = name };

    /// <summary>Whether the plan can be applied.</summary>
    public bool CanApply => Blockers.Count == 0 && Album is not null;
}

/// <summary>Builds the replacement plan of a ripped album. Pure: reads nothing from disk except what it is given.</summary>
internal static class ReplaceAlbumPlanner
{
    private const double MinimumAcceptedScore = 0.5;
    private const double AmbiguityMargin = 0.02;

    /// <summary>Finds the library albums a ripped album can replace: same artist, same album name once decorations are dropped.</summary>
    public static IReadOnlyList<LibraryAlbum> FindCandidates(IReadOnlyList<RipFile> rips, IEnumerable<LibraryAlbum> albums)
    {
        RipFile? first = rips.FirstOrDefault();

        if (first is null)
            return [];

        string artistKey = first.Artist.ToIndexKey();
        string albumKey = TitleMatcher.NormalizeAlbum(first.Album);

        return albums
            .Where(album => album.ArtistName.ToIndexKey() == artistKey && TitleMatcher.NormalizeAlbum(album.Name) == albumKey)
            .ToList();
    }

    /// <summary>Plans the replacement of <paramref name="album"/> by the files of <paramref name="ripFolder"/>.</summary>
    /// <param name="ripFolder">Folder of the ripped album.</param>
    /// <param name="rips">Audio files of the ripped album.</param>
    /// <param name="album">Library album to replace.</param>
    /// <param name="existingFiles">Tells whether a file exists on disk.</param>
    /// <param name="allowLowerQuality">Replace a track even when the new file has a lower bitrate.</param>
    public static ReplaceAlbumPlan Plan(string ripFolder, IReadOnlyList<RipFile> rips, LibraryAlbum album, Func<string, bool> existingFiles, bool allowLowerQuality)
    {
        List<string> blockers = [];
        string newAlbumName = rips.Select(r => r.Album).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a)) ?? album.Name;

        List<string> folders = album.Tracks
            .Select(t => Path.GetDirectoryName(t.MusicFile) ?? string.Empty)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string targetFolder = folders.Count == 1 ? folders[0] : string.Empty;

        if (folders.Count != 1)
            blockers.Add($"the library tracks span {folders.Count} folders");

        if (album.ArtistRenamePending)
            blockers.Add("an artist rename is still in progress in Rok");

        if (rips.Select(r => r.Album.ToIndexKey()).Distinct().Count() > 1)
            blockers.Add("the ripped files carry more than one album tag");

        List<(RipFile Rip, LibraryTrack Track, double TitleScore)> pairs = Match(rips, album.Tracks);

        List<TrackReplacement> replacements = [];
        List<TrackReplacement> skipped = [];
        HashSet<long> replacedIds = [];
        HashSet<RipFile> pairedRips = [];

        foreach ((RipFile rip, LibraryTrack track, double titleScore) in pairs)
        {
            pairedRips.Add(rip);
            bool lower = rip.Bitrate < track.Bitrate;
            TrackReplacement replacement = new(rip, track, Path.Combine(targetFolder, Path.GetFileName(rip.Path)), titleScore, lower);

            if (lower && !allowLowerQuality)
            {
                skipped.Add(replacement);
                continue;
            }

            replacements.Add(replacement);
            replacedIds.Add(track.Id);
        }

        List<TrackAddition> additions = rips
            .Where(r => !pairedRips.Contains(r))
            .Select(r => new TrackAddition(r, Path.Combine(targetFolder, Path.GetFileName(r.Path))))
            .ToList();

        List<LibraryTrack> kept = album.Tracks.Where(t => !replacedIds.Contains(t.Id)).ToList();

        if (targetFolder.Length > 0)
            blockers.AddRange(DestinationConflicts(replacements, additions, kept, existingFiles));

        return new ReplaceAlbumPlan(ripFolder, album, targetFolder, newAlbumName, replacements, additions, kept, skipped, blockers);
    }

    /// <summary>A plan for a ripped album that matches no library album, or several.</summary>
    public static ReplaceAlbumPlan Unresolved(string ripFolder, IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryAlbum> candidates)
    {
        string reason = candidates.Count == 0
            ? "no library album matches the artist and album tags"
            : $"{candidates.Count} library albums match ({string.Join(", ", candidates.Select(c => $"#{c.Id} '{c.Name}'"))}): pass --album-id";

        string name = rips.FirstOrDefault()?.Album ?? string.Empty;

        return new ReplaceAlbumPlan(ripFolder, null, string.Empty, name, [], [], [], [], [reason]);
    }

    /// <summary>
    /// Pairs ripped files with library tracks one to one. The title decides, the duration confirms, the track number only
    /// breaks ties. A file whose best pairing is not clearly better than the next one stays unpaired.
    /// </summary>
    internal static List<(RipFile Rip, LibraryTrack Track, double TitleScore)> Match(IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryTrack> tracks)
    {
        List<(RipFile Rip, LibraryTrack Track, double TitleScore, double Score)> candidates = [];

        foreach (RipFile rip in rips)
        {
            string ripTitle = TitleMatcher.NormalizeTitle(rip.Title);

            foreach (LibraryTrack track in tracks)
            {
                double titleScore = TitleMatcher.Similarity(ripTitle, TitleMatcher.NormalizeTitle(track.Title));
                double? score = Score(titleScore, Math.Abs(rip.DurationSeconds - track.DurationSeconds), rip.TrackNumber, track.TrackNumber);

                if (score is { } value)
                    candidates.Add((rip, track, titleScore, value));
            }
        }

        List<(RipFile, LibraryTrack, double)> result = [];
        HashSet<RipFile> usedRips = [];
        HashSet<long> usedTracks = [];

        foreach (var best in candidates.OrderByDescending(c => c.Score))
        {
            if (usedRips.Contains(best.Rip) || usedTracks.Contains(best.Track.Id))
                continue;

            bool ambiguous = candidates.Any(other =>
                !(other.Rip == best.Rip && other.Track.Id == best.Track.Id)
                && (other.Rip == best.Rip || other.Track.Id == best.Track.Id)
                && !usedRips.Contains(other.Rip)
                && !usedTracks.Contains(other.Track.Id)
                && best.Score - other.Score < AmbiguityMargin);

            usedRips.Add(best.Rip);
            usedTracks.Add(best.Track.Id);

            if (!ambiguous)
                result.Add((best.Rip, best.Track, best.TitleScore));
        }

        return result;
    }

    /// <summary>
    /// Score of a pairing, or <c>null</c> when the two cannot be the same recording. The same title at the same position
    /// is accepted whatever the duration: a poor old file is often truncated.
    /// </summary>
    /// <param name="titleScore">Similarity of the normalized titles, from 0 to 1.</param>
    /// <param name="durationGap">Absolute duration difference, in seconds.</param>
    /// <param name="ripNumber">Track number of the ripped file.</param>
    /// <param name="trackNumber">Track number of the library track (0 or null when unknown).</param>
    internal static double? Score(double titleScore, long durationGap, int? ripNumber, int? trackNumber)
    {
        bool sameNumber = ripNumber is > 0 && ripNumber == trackNumber;

        bool accepted = (titleScore >= 0.8 && durationGap <= 15)
                        || (titleScore >= MinimumAcceptedScore && durationGap <= 4)
                        || (sameNumber && titleScore >= 0.3 && durationGap <= 2)
                        || (sameNumber && titleScore >= 0.95);

        if (!accepted)
            return null;

        double score = titleScore;

        if (durationGap <= 2)
            score += 0.2;

        if (sameNumber)
            score += 0.1;

        return score;
    }

    private static IEnumerable<string> DestinationConflicts(
        IReadOnlyList<TrackReplacement> replacements,
        IReadOnlyList<TrackAddition> additions,
        IReadOnlyList<LibraryTrack> kept,
        Func<string, bool> existingFiles)
    {
        HashSet<string> replacedPaths = new(replacements.Select(r => r.Track.MusicFile), StringComparer.OrdinalIgnoreCase);
        HashSet<string> keptPaths = new(kept.Select(t => t.MusicFile), StringComparer.OrdinalIgnoreCase);

        foreach (string destination in replacements.Select(r => r.Destination).Concat(additions.Select(a => a.Destination)))
        {
            if (keptPaths.Contains(destination))
                yield return $"'{Path.GetFileName(destination)}' would overwrite a library track that is kept";
            else if (!replacedPaths.Contains(destination) && existingFiles(destination))
                yield return $"'{Path.GetFileName(destination)}' already exists in the library folder";
        }
    }
}