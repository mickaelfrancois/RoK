namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>Lowest and highest bitrate of a set of tracks, in kbit/s.</summary>
/// <param name="MinKbps">Lowest bitrate, 0 when there is no track.</param>
/// <param name="MaxKbps">Highest bitrate, 0 when there is no track.</param>
public sealed record BitrateRange(long MinKbps, long MaxKbps);

/// <summary>What replacing an album by a rip would do, before anything is changed.</summary>
/// <param name="Plan">The replacement plan, blockers included.</param>
/// <param name="Rips">The files read from the rip folder, to give back as cache when the user changes a pairing.</param>
/// <param name="PlanKey">Key of the plan with the rip's own album name; the apply must give it back.</param>
/// <param name="Before">Bitrates of the album tracks now.</param>
/// <param name="After">Bitrates of the album tracks after the replacement.</param>
public sealed record AlbumReplacementPreview(ReplaceAlbumPlan Plan, RipFolderContent Rips, string PlanKey, BitrateRange Before, BitrateRange After)
{
    /// <summary>Gets the rip cover and the current one; <see langword="null"/> when the rip folder has no readable cover.</summary>
    public CoverChoice? Cover { get; init; }

    /// <summary>Gets whether the rip differs so much from the album that taking it as it is should be offered first.</summary>
    public bool WholeReplacementSuggested { get; init; }
}

/// <summary>Outcome of a replacement that was applied.</summary>
/// <param name="Applied">Whether the files and the database were changed.</param>
/// <param name="Warnings">Problems left after the database commit, which need a manual action.</param>
public sealed record AlbumReplacementOutcome(bool Applied, IReadOnlyList<string> Warnings);