using Rok.Shared.Extensions;

namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>One audio file of a ripped album, as its tag reads.</summary>
/// <param name="Path">Full path of the ripped file.</param>
/// <param name="Title">Title tag.</param>
/// <param name="TrackNumber">Track number tag.</param>
/// <param name="DurationSeconds">Audio duration.</param>
/// <param name="Bitrate">Audio bitrate in bit/s.</param>
/// <param name="Artist">Artist as Rok reads it.</param>
/// <param name="Album">Album tag.</param>
public sealed record RipFile(string Path, string Title, int? TrackNumber, int DurationSeconds, int Bitrate, string Artist, string Album);

/// <summary>One track of the library, as the database holds it.</summary>
/// <param name="Id">Track identifier.</param>
/// <param name="Title">Title in the database.</param>
/// <param name="TrackNumber">Track number in the database.</param>
/// <param name="DurationSeconds">Duration in the database.</param>
/// <param name="Bitrate">Bitrate in bit/s.</param>
/// <param name="MusicFile">Full path of the file, verbatim.</param>
/// <param name="ArtistName">Name of the track artist, verbatim.</param>
/// <param name="GenreName">Name of the track genre, verbatim; <c>null</c> when the track has none.</param>
public sealed record LibraryTrack(long Id, string Title, int? TrackNumber, long DurationSeconds, long Bitrate, string MusicFile, string ArtistName, string? GenreName);

/// <summary>One album of the library with its tracks.</summary>
/// <param name="Id">Album identifier.</param>
/// <param name="Name">Album name in the database.</param>
/// <param name="ArtistName">Name of the album artist, verbatim.</param>
/// <param name="GenreName">Name of the album genre, verbatim; <c>null</c> when the album has none.</param>
/// <param name="ArtistRenamePending">Whether an artist rename of this album is still in progress in Rok.</param>
/// <param name="Tracks">Tracks of the album.</param>
/// <param name="HasPendingTagWrites">Whether a track of the album still has tag fields to write to its file.</param>
public sealed record LibraryAlbum(
    long Id,
    string Name,
    string ArtistName,
    string? GenreName,
    bool ArtistRenamePending,
    IReadOnlyList<LibraryTrack> Tracks,
    bool HasPendingTagWrites = false);

/// <summary>A ripped file that replaces a library track.</summary>
/// <param name="Rip">The new file.</param>
/// <param name="Track">The track it replaces.</param>
/// <param name="Destination">Final path of the new file in the library folder.</param>
/// <param name="TitleScore">Title similarity, from 0 to 1.</param>
/// <param name="IsLowerQuality">Whether the new file has a lower bitrate than the old one.</param>
public sealed record TrackReplacement(RipFile Rip, LibraryTrack Track, string Destination, double TitleScore, bool IsLowerQuality);

/// <summary>A ripped file without a matching track: it is added to the album.</summary>
/// <param name="Rip">The new file.</param>
/// <param name="Destination">Final path of the new file in the library folder.</param>
public sealed record TrackAddition(RipFile Rip, string Destination);

/// <summary>Why a replacement cannot be applied.</summary>
public enum EReplaceBlocker
{
    /// <summary>The library tracks of the album span several folders.</summary>
    MultipleFolders,

    /// <summary>An artist rename of the album is still in progress.</summary>
    ArtistRenamePending,

    /// <summary>The ripped files carry more than one album tag.</summary>
    MultipleAlbumTags,

    /// <summary>A destination file name is already taken in the library folder.</summary>
    DestinationOccupied,

    /// <summary>The rip folder is a library folder, inside one, or the album folder itself.</summary>
    RipInsideLibrary,

    /// <summary>The album has tag writes still waiting for their file.</summary>
    PendingTagWrites,

    /// <summary>Another album of the same artist already has the new album name.</summary>
    AlbumNameTaken,

    /// <summary>Some ripped files could not be read.</summary>
    UnreadableRipFiles,

    /// <summary>The rip folder holds no audio file.</summary>
    NoRipFile,

    /// <summary>No library album, or several, match the rip.</summary>
    Unresolved,

    /// <summary>The ripper is still writing the rip folder.</summary>
    RipCaptureInProgress
}

/// <summary>A reason why the album cannot be replaced.</summary>
/// <param name="Kind">The kind of blocker.</param>
/// <param name="Detail">Variable part of the reason (file name, folder, count…), when there is one.</param>
public sealed record ReplaceBlocker(EReplaceBlocker Kind, string? Detail = null);

/// <summary>Why a pairing needs the user's eye.</summary>
public enum EReviewReason
{
    /// <summary>Several pairings are almost as good: the planner did not choose.</summary>
    Ambiguous,

    /// <summary>The pairing is accepted but the durations differ noticeably.</summary>
    DurationGap,

    /// <summary>The ripped file has a lower bitrate: it is left out until the user forces it.</summary>
    LowerQuality
}

/// <summary>A library track whose pairing the user should check.</summary>
/// <param name="Track">The library track.</param>
/// <param name="Current">The pairing the plan holds for it; <c>null</c> when none is proposed.</param>
/// <param name="Candidates">Ripped files that can replace the track.</param>
/// <param name="Reason">Why the pairing is reviewed.</param>
public sealed record PairingReview(LibraryTrack Track, TrackReplacement? Current, IReadOnlyList<RipFile> Candidates, EReviewReason Reason);

/// <summary>What the user decided about the plan.</summary>
/// <param name="AllowLowerQuality">Replace a track even when the new file has a lower bitrate.</param>
/// <param name="ForcedPairings">
/// Track id to ripped file path. A <c>null</c> path keeps the current track and drops the candidates of that track; when the whole album
/// is replaced, it removes the track and the candidates are added.
/// </param>
/// <param name="LibraryRoots">Library root folders, to refuse a rip that lives inside the library.</param>
public sealed record ReplacePlanOptions(bool AllowLowerQuality, IReadOnlyDictionary<long, string?> ForcedPairings, IReadOnlyList<string> LibraryRoots)
{
    /// <summary>
    /// Takes the rip as it is: every ripped file goes into the album, tracks are paired on their title alone to keep their history,
    /// and the library tracks left without a ripped file are removed. A forced <c>null</c> pairing then removes the track.
    /// </summary>
    public bool ReplaceWholeAlbum { get; init; }

    /// <summary>Options with no forced pairing and no library root.</summary>
    /// <param name="allowLowerQuality">Replace a track even when the new file has a lower bitrate.</param>
    public ReplacePlanOptions(bool allowLowerQuality)
        : this(allowLowerQuality, new Dictionary<long, string?>(), [])
    {
    }
}

/// <summary>Everything a replacement of one album would do. Nothing is applied when <see cref="Blockers"/> is not empty.</summary>
/// <param name="RipFolder">Folder of the ripped album.</param>
/// <param name="Album">Library album, <c>null</c> when none matches.</param>
/// <param name="TargetFolder">Library folder of the album.</param>
/// <param name="NewAlbumName">Album name after the replacement (the rip's album tag).</param>
/// <param name="Replacements">Tracks whose file is replaced.</param>
/// <param name="Additions">Ripped files added to the album.</param>
/// <param name="KeptTracks">Library tracks left as they are; always empty when the whole album is replaced.</param>
/// <param name="SkippedLowerQuality">Pairings left out because the new file has a lower bitrate.</param>
/// <param name="Blockers">Reasons why the album cannot be replaced.</param>
public sealed record ReplaceAlbumPlan(
    string RipFolder,
    LibraryAlbum? Album,
    string TargetFolder,
    string NewAlbumName,
    IReadOnlyList<TrackReplacement> Replacements,
    IReadOnlyList<TrackAddition> Additions,
    IReadOnlyList<LibraryTrack> KeptTracks,
    IReadOnlyList<TrackReplacement> SkippedLowerQuality,
    IReadOnlyList<ReplaceBlocker> Blockers)
{
    /// <summary>Whether the library album name changes beyond letter case, so the kept files need the new album tag.</summary>
    public bool AlbumKeyChanges => Album is not null && Album.Name.ToIndexKey() != NewAlbumName.ToIndexKey();

    /// <summary>Whether the rip names the album differently from the library beyond letter case, so the user must choose the name to keep; a letter case change alone takes the rip name.</summary>
    public bool AlbumNameDiffers => Album is not null && !string.Equals(Album.Name, RipAlbumName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Album name the rip carries.</summary>
    public string RipAlbumName { get; init; } = NewAlbumName;

    /// <summary>Ripped files the user chose not to copy: they are neither replacements nor additions.</summary>
    public IReadOnlyList<RipFile> ExcludedRips { get; init; } = [];

    /// <summary>Rip cover to copy into the album folder; <see langword="null"/> keeps the current cover.</summary>
    public CoverCopy? Cover { get; init; }

    /// <summary>Pairings the user should check.</summary>
    public IReadOnlyList<PairingReview> Reviews { get; init; } = [];

    /// <summary>Whether the rip is taken as it is: see <see cref="ReplacePlanOptions.ReplaceWholeAlbum"/>.</summary>
    public bool ReplacesWholeAlbum { get; init; }

    /// <summary>Library tracks without a ripped file when the whole album is replaced: their file goes to the Recycle Bin and their row is deleted.</summary>
    public IReadOnlyList<LibraryTrack> RemovedTracks { get; init; } = [];

    /// <summary>The same plan with the album name the user chose; the ripped files then get this name in their tag.</summary>
    public ReplaceAlbumPlan WithAlbumName(string name) => this with { NewAlbumName = name };

    /// <summary>Whether the plan can be applied.</summary>
    public bool CanApply => Blockers.Count == 0 && Album is not null;
}

/// <summary>Builds the replacement plan of a ripped album. Pure: reads nothing from disk except what it is given.</summary>
public static class ReplaceAlbumPlanner
{
    /// <summary>Duration difference, in seconds, above which an accepted pairing is shown for review.</summary>
    public const int ReviewDurationGapSeconds = 4;

    /// <summary>Lowest title similarity that pairs a ripped file with a track when the whole album is replaced.</summary>
    public const double WholeAlbumMinimumTitleScore = 0.7;

    private const double MinimumAcceptedScore = 0.5;
    private const double AmbiguityMargin = 0.02;
    private const long WholeAlbumSameDurationSeconds = 4;
    private const double WholeAlbumSameDurationBonus = 0.1;

    /// <summary>
    /// Whether the rip differs so much from the library album that taking it as it is should be offered first:
    /// the track counts differ, or library tracks stay without a ripped file while ripped files have no track.
    /// </summary>
    /// <param name="plan">A plan built without <see cref="ReplacePlanOptions.ReplaceWholeAlbum"/>.</param>
    /// <param name="ripCount">Number of audio files in the rip folder.</param>
    public static bool SuggestsWholeReplacement(ReplaceAlbumPlan plan, int ripCount)
    {
        if (plan.Album is null || plan.ReplacesWholeAlbum)
            return false;

        return plan.Album.Tracks.Count != ripCount || (plan.KeptTracks.Count > 0 && plan.Additions.Count > 0);
    }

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
    public static ReplaceAlbumPlan Plan(string ripFolder, IReadOnlyList<RipFile> rips, LibraryAlbum album, Func<string, bool> existingFiles, bool allowLowerQuality) =>
        Plan(ripFolder, rips, album, existingFiles, new ReplacePlanOptions(allowLowerQuality));

    /// <summary>Plans the replacement of <paramref name="album"/> by the files of <paramref name="ripFolder"/>, with the user's decisions.</summary>
    /// <param name="ripFolder">Folder of the ripped album.</param>
    /// <param name="rips">Audio files of the ripped album.</param>
    /// <param name="album">Library album to replace.</param>
    /// <param name="existingFiles">Tells whether a file exists on disk.</param>
    /// <param name="options">Lower-quality policy, forced pairings and library roots.</param>
    public static ReplaceAlbumPlan Plan(string ripFolder, IReadOnlyList<RipFile> rips, LibraryAlbum album, Func<string, bool> existingFiles, ReplacePlanOptions options)
    {
        List<ReplaceBlocker> blockers = [];
        string newAlbumName = rips
            .Select(r => string.IsNullOrWhiteSpace(r.Album) ? string.Empty : TitleMatcher.CleanTitle(r.Album))
            .FirstOrDefault(a => a.Length > 0) ?? album.Name;

        List<string> folders = album.Tracks
            .Select(t => Path.GetDirectoryName(t.MusicFile) ?? string.Empty)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string targetFolder = folders.Count == 1 ? folders[0] : string.Empty;

        if (rips.Count == 0)
            blockers.Add(new ReplaceBlocker(EReplaceBlocker.NoRipFile));

        if (folders.Count != 1)
            blockers.Add(new ReplaceBlocker(EReplaceBlocker.MultipleFolders, folders.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        if (album.ArtistRenamePending)
            blockers.Add(new ReplaceBlocker(EReplaceBlocker.ArtistRenamePending));

        if (rips.Select(r => r.Album.ToIndexKey()).Distinct().Count() > 1)
            blockers.Add(new ReplaceBlocker(EReplaceBlocker.MultipleAlbumTags));

        if (album.HasPendingTagWrites)
            blockers.Add(new ReplaceBlocker(EReplaceBlocker.PendingTagWrites));

        if (IsInsideLibrary(ripFolder, targetFolder, options.LibraryRoots))
            blockers.Add(new ReplaceBlocker(EReplaceBlocker.RipInsideLibrary, ripFolder));

        List<TrackReplacement> replacements = [];
        List<TrackReplacement> skipped = [];
        List<PairingReview> reviews = [];
        HashSet<long> replacedIds = [];
        HashSet<RipFile> replacedRips = [];
        HashSet<RipFile> pairedRips = [];
        HashSet<RipFile> outOfPoolRips = [];
        HashSet<long> outOfPoolTracks = [];
        List<RipFile> excluded = [];

        bool whole = options.ReplaceWholeAlbum;
        bool allowLowerQuality = options.AllowLowerQuality || whole;

        ApplyForcedPairings(rips, album, targetFolder, options.ForcedPairings, whole, replacements, replacedIds, replacedRips, pairedRips, outOfPoolRips, outOfPoolTracks, excluded);

        List<RipFile> poolRips = rips.Where(r => !outOfPoolRips.Contains(r)).ToList();
        List<LibraryTrack> poolTracks = album.Tracks.Where(t => !outOfPoolTracks.Contains(t.Id)).ToList();
        MatchResult match = whole ? MatchByTitle(poolRips, poolTracks) : MatchDetailed(poolRips, poolTracks);

        foreach ((RipFile rip, LibraryTrack track, double titleScore) in match.Pairs)
        {
            pairedRips.Add(rip);
            bool lower = rip.Bitrate < track.Bitrate;
            TrackReplacement replacement = new(rip, track, Path.Combine(targetFolder, Path.GetFileName(rip.Path)), titleScore, lower);

            if (lower && !allowLowerQuality)
            {
                skipped.Add(replacement);
                reviews.Add(new PairingReview(track, replacement, [rip], EReviewReason.LowerQuality));
                continue;
            }

            replacements.Add(replacement);
            replacedIds.Add(track.Id);
            replacedRips.Add(rip);

            if (!whole && Math.Abs(rip.DurationSeconds - track.DurationSeconds) > ReviewDurationGapSeconds)
                reviews.Add(new PairingReview(track, replacement, [rip], EReviewReason.DurationGap));
        }

        reviews.AddRange(AmbiguousReviews(match.Ambiguous, replacedIds, replacedRips));

        HashSet<RipFile> heldRips = whole ? [] : [.. match.Ambiguous.Select(a => a.Rip)];

        List<TrackAddition> additions = rips
            .Where(r => !pairedRips.Contains(r) && !heldRips.Contains(r) && !outOfPoolRips.Contains(r))
            .Select(r => new TrackAddition(r, Path.Combine(targetFolder, Path.GetFileName(r.Path))))
            .ToList();

        List<LibraryTrack> unpaired = album.Tracks.Where(t => !replacedIds.Contains(t.Id)).ToList();
        List<LibraryTrack> kept = whole ? [] : unpaired;
        List<LibraryTrack> removed = whole ? unpaired : [];

        if (targetFolder.Length > 0)
            blockers.AddRange(DestinationConflicts(replacements, additions, kept, removed, existingFiles));

        return new ReplaceAlbumPlan(ripFolder, album, targetFolder, newAlbumName, replacements, additions, kept, skipped, blockers)
        {
            ExcludedRips = excluded,
            Reviews = reviews,
            ReplacesWholeAlbum = whole,
            RemovedTracks = removed
        };
    }

    /// <summary>A plan for a ripped album that matches no library album, or several.</summary>
    public static ReplaceAlbumPlan Unresolved(string ripFolder, IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryAlbum> candidates)
    {
        string reason = candidates.Count == 0
            ? "no library album matches the artist and album tags"
            : $"{candidates.Count} library albums match ({string.Join(", ", candidates.Select(c => $"#{c.Id} '{c.Name}'"))}): pass --album-id";

        string name = rips.FirstOrDefault()?.Album ?? string.Empty;

        return new ReplaceAlbumPlan(ripFolder, null, string.Empty, name, [], [], [], [], [new ReplaceBlocker(EReplaceBlocker.Unresolved, reason)]);
    }

    /// <summary>
    /// A stable key of what the plan does: the mode, the pairings, the additions, the removed tracks, the excluded files and the final album name.
    /// Two plans with the same key do the same thing.
    /// </summary>
    public static string PlanKey(ReplaceAlbumPlan plan)
    {
        IEnumerable<string> pairs = plan.Replacements.Select(r => $"R:{r.Track.Id}|{r.Rip.Path}");
        IEnumerable<string> additions = plan.Additions.Select(a => $"A:{a.Rip.Path}");
        IEnumerable<string> excluded = plan.ExcludedRips.Select(r => $"X:{r.Path}");
        IEnumerable<string> removed = plan.RemovedTracks.Select(t => $"D:{t.Id}");
        string mode = plan.ReplacesWholeAlbum ? "mode:whole" : "mode:pair";

        IEnumerable<string> lines = new[] { $"album:{plan.Album?.Id}", $"name:{plan.NewAlbumName}", mode }
            .Concat(pairs.Order(StringComparer.Ordinal))
            .Concat(additions.Order(StringComparer.Ordinal))
            .Concat(removed.Order(StringComparer.Ordinal))
            .Concat(excluded.Order(StringComparer.Ordinal));

        return string.Join('\n', lines);
    }

    /// <summary>
    /// Pairs ripped files with library tracks one to one. The title decides, the duration confirms, the track number only
    /// breaks ties. A file whose best pairing is not clearly better than the next one stays unpaired.
    /// </summary>
    internal static List<(RipFile Rip, LibraryTrack Track, double TitleScore)> Match(IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryTrack> tracks) =>
        MatchDetailed(rips, tracks).Pairs;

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

    private static MatchResult MatchDetailed(IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryTrack> tracks) =>
        PairBest(rips, tracks, ScorePair);

    /// <summary>
    /// Pairs on the title, for a rip taken as it is: the library album may hold mislabelled or truncated files, so neither the
    /// duration nor the track number decides a pairing. The same duration only breaks a tie between close titles, such as a
    /// misspelt copy of the same recording.
    /// </summary>
    private static MatchResult MatchByTitle(IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryTrack> tracks) =>
        PairBest(rips, tracks, (rip, track) =>
        {
            double titleScore = TitleScore(rip, track);

            if (titleScore < WholeAlbumMinimumTitleScore)
                return (titleScore, null);

            bool sameDuration = Math.Abs(rip.DurationSeconds - track.DurationSeconds) <= WholeAlbumSameDurationSeconds;

            return (titleScore, sameDuration ? titleScore + WholeAlbumSameDurationBonus : titleScore);
        });

    private static MatchResult PairBest(IReadOnlyList<RipFile> rips, IReadOnlyList<LibraryTrack> tracks, Func<RipFile, LibraryTrack, (double TitleScore, double? Score)> scorer)
    {
        List<(RipFile Rip, LibraryTrack Track, double TitleScore, double Score)> candidates = [];

        foreach (RipFile rip in rips)
        {
            foreach (LibraryTrack track in tracks)
            {
                (double titleScore, double? score) = scorer(rip, track);

                if (score is { } value)
                    candidates.Add((rip, track, titleScore, value));
            }
        }

        List<(RipFile, LibraryTrack, double)> result = [];
        List<(RipFile Rip, LibraryTrack Track)> ambiguousPairs = [];
        HashSet<RipFile> usedRips = [];
        HashSet<long> usedTracks = [];

        foreach (var best in candidates.OrderByDescending(c => c.Score))
        {
            if (usedRips.Contains(best.Rip) || usedTracks.Contains(best.Track.Id))
                continue;

            List<(RipFile Rip, LibraryTrack Track, double TitleScore, double Score)> rivals = candidates
                .Where(other =>
                    !(other.Rip == best.Rip && other.Track.Id == best.Track.Id)
                    && (other.Rip == best.Rip || other.Track.Id == best.Track.Id)
                    && !usedRips.Contains(other.Rip)
                    && !usedTracks.Contains(other.Track.Id)
                    && best.Score - other.Score < AmbiguityMargin)
                .ToList();

            usedRips.Add(best.Rip);
            usedTracks.Add(best.Track.Id);

            if (rivals.Count == 0)
            {
                result.Add((best.Rip, best.Track, best.TitleScore));
                continue;
            }

            ambiguousPairs.Add((best.Rip, best.Track));
            ambiguousPairs.AddRange(rivals.Select(r => (r.Rip, r.Track)));
        }

        return new MatchResult(result, ambiguousPairs);
    }

    private static double TitleScore(RipFile rip, LibraryTrack track) =>
        TitleMatcher.Similarity(TitleMatcher.NormalizeTitle(rip.Title), TitleMatcher.NormalizeTitle(track.Title));

    private static (double TitleScore, double? Score) ScorePair(RipFile rip, LibraryTrack track)
    {
        double titleScore = TitleScore(rip, track);
        double? score = Score(titleScore, Math.Abs(rip.DurationSeconds - track.DurationSeconds), rip.TrackNumber, track.TrackNumber);

        return (titleScore, score);
    }

    private static void ApplyForcedPairings(
        IReadOnlyList<RipFile> rips,
        LibraryAlbum album,
        string targetFolder,
        IReadOnlyDictionary<long, string?> forced,
        bool whole,
        List<TrackReplacement> replacements,
        HashSet<long> replacedIds,
        HashSet<RipFile> replacedRips,
        HashSet<RipFile> pairedRips,
        HashSet<RipFile> outOfPoolRips,
        HashSet<long> outOfPoolTracks,
        List<RipFile> excluded)
    {
        foreach ((long trackId, string? ripPath) in forced.Where(f => f.Value is not null))
        {
            LibraryTrack? track = album.Tracks.FirstOrDefault(t => t.Id == trackId);
            RipFile? rip = rips.FirstOrDefault(r => string.Equals(r.Path, ripPath, StringComparison.OrdinalIgnoreCase));

            if (track is null || rip is null || outOfPoolRips.Contains(rip))
                continue;

            (double titleScore, _) = ScorePair(rip, track);
            replacements.Add(new TrackReplacement(rip, track, Path.Combine(targetFolder, Path.GetFileName(rip.Path)), titleScore, rip.Bitrate < track.Bitrate));
            replacedIds.Add(track.Id);
            replacedRips.Add(rip);
            pairedRips.Add(rip);
            outOfPoolRips.Add(rip);
            outOfPoolTracks.Add(track.Id);
        }

        foreach ((long trackId, _) in forced.Where(f => f.Value is null))
        {
            LibraryTrack? track = album.Tracks.FirstOrDefault(t => t.Id == trackId);

            if (track is null || outOfPoolTracks.Contains(track.Id))
                continue;

            outOfPoolTracks.Add(track.Id);

            if (whole)
                continue;

            foreach (RipFile rip in rips.Where(r => !outOfPoolRips.Contains(r) && ScorePair(r, track).Score is not null).ToList())
            {
                excluded.Add(rip);
                outOfPoolRips.Add(rip);
            }
        }
    }

    private static List<PairingReview> AmbiguousReviews(
        IReadOnlyList<(RipFile Rip, LibraryTrack Track)> ambiguous,
        HashSet<long> replacedIds,
        HashSet<RipFile> replacedRips)
    {
        List<PairingReview> reviews = [];

        foreach (var group in ambiguous.Where(a => !replacedIds.Contains(a.Track.Id)).GroupBy(a => a.Track.Id))
        {
            List<RipFile> candidates = group.Select(a => a.Rip).Where(r => !replacedRips.Contains(r)).Distinct().ToList();

            if (candidates.Count > 0)
                reviews.Add(new PairingReview(group.First().Track, null, candidates, EReviewReason.Ambiguous));
        }

        return reviews;
    }

    private static bool IsInsideLibrary(string ripFolder, string targetFolder, IReadOnlyList<string> libraryRoots)
    {
        string rip = Normalize(ripFolder);

        if (rip.Length == 0)
            return false;

        if (targetFolder.Length > 0 && IsSameOrUnder(rip, Normalize(targetFolder)))
            return true;

        return libraryRoots
            .Select(Normalize)
            .Where(root => root.Length > 0)
            .Any(root => IsSameOrUnder(rip, root));
    }

    private static string Normalize(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return string.Empty;

        return Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool IsSameOrUnder(string folder, string root) =>
        string.Equals(folder, root, StringComparison.OrdinalIgnoreCase)
        || folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<ReplaceBlocker> DestinationConflicts(
        IReadOnlyList<TrackReplacement> replacements,
        IReadOnlyList<TrackAddition> additions,
        IReadOnlyList<LibraryTrack> kept,
        IReadOnlyList<LibraryTrack> removed,
        Func<string, bool> existingFiles)
    {
        HashSet<string> replacedPaths = new(replacements.Select(r => r.Track.MusicFile).Concat(removed.Select(t => t.MusicFile)), StringComparer.OrdinalIgnoreCase);
        HashSet<string> keptPaths = new(kept.Select(t => t.MusicFile), StringComparer.OrdinalIgnoreCase);

        foreach (string destination in replacements.Select(r => r.Destination).Concat(additions.Select(a => a.Destination)))
        {
            if (keptPaths.Contains(destination) || (!replacedPaths.Contains(destination) && existingFiles(destination)))
                yield return new ReplaceBlocker(EReplaceBlocker.DestinationOccupied, Path.GetFileName(destination));
        }
    }

    private sealed record MatchResult(
        List<(RipFile Rip, LibraryTrack Track, double TitleScore)> Pairs,
        List<(RipFile Rip, LibraryTrack Track)> Ambiguous);
}