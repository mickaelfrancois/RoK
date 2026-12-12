using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Pictures;
using Rok.Application.Interfaces.Repositories;
using Rok.Application.Player;

namespace Rok.Application.Features.LibraryHealth.Replace;

/// <summary>
/// Replaces an album by a rip: previews the plan, then applies it under the library write gate.
/// Every database access stays on the caller context: the application shares a single SQLite connection,
/// so no <c>ConfigureAwait(false)</c> may precede a repository call in this chain.
/// </summary>
public sealed class AlbumReplacementService(
    IAlbumReplacementRepository repository,
    IRipFolderReader ripReader,
    ICoverReader coverReader,
    IAlbumPicture albumPicture,
    AlbumReplacementRunner runner,
    IFolderResolver folderResolver,
    IAppOptions options,
    IFileSystem fileSystem,
    IPlayerService playerService,
    IImport import,
    ILibraryWriteGate libraryWriteGate)
{
    /// <summary>Tells what the replacement would do, without changing anything.</summary>
    /// <param name="albumId">The library album.</param>
    /// <param name="ripFolder">Folder of the rip.</param>
    /// <param name="forcedPairings">Track id to ripped file path chosen by the user; a null path keeps the current track.</param>
    /// <param name="replaceWholeAlbum">Whether the rip is taken as it is and the tracks without a ripped file are removed.</param>
    /// <param name="cachedRips">Files already read from <paramref name="ripFolder"/>, to skip reading it again.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<Result<AlbumReplacementPreview>> PreviewAsync(
        long albumId,
        string ripFolder,
        IReadOnlyDictionary<long, string?> forcedPairings,
        bool replaceWholeAlbum,
        RipFolderContent? cachedRips,
        CancellationToken cancellationToken)
    {
        Result<Built> built = await BuildAsync(albumId, ripFolder, forcedPairings, replaceWholeAlbum, cachedRips, null, cancellationToken);

        if (built.IsFailure)
            return Result<AlbumReplacementPreview>.Fail(built.Errors);

        ReplaceAlbumPlan plan = built.Value.Plan;
        CoverChoice? cover = await GetCoverChoiceAsync(ripFolder, plan.TargetFolder, cancellationToken);

        return Result<AlbumReplacementPreview>.Ok(new AlbumReplacementPreview(
            plan,
            built.Value.Rips,
            built.Value.Key,
            BitrateOf(plan.Album!.Tracks.Select(t => t.Bitrate)),
            BitrateOf(AfterBitrates(plan)))
        {
            Cover = cover,
            WholeReplacementSuggested = ReplaceAlbumPlanner.SuggestsWholeReplacement(plan, built.Value.Rips.Rips.Count)
        });
    }

    /// <summary>Replaces the album. The plan is rebuilt first and must match the one the user confirmed.</summary>
    /// <param name="albumId">The library album.</param>
    /// <param name="ripFolder">Folder of the rip.</param>
    /// <param name="forcedPairings">Track id to ripped file path chosen by the user; a null path keeps the current track.</param>
    /// <param name="replaceWholeAlbum">Whether the rip is taken as it is and the tracks without a ripped file are removed.</param>
    /// <param name="albumName">Album name the user chose, <c>null</c> to take the rip's name. Not part of the confirmed key.</param>
    /// <param name="copyCover">Whether the rip cover replaces the album cover. Not part of the confirmed key.</param>
    /// <param name="confirmedKey">The <see cref="AlbumReplacementPreview.PlanKey"/> the user confirmed.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<Result<AlbumReplacementOutcome>> ApplyAsync(
        long albumId,
        string ripFolder,
        IReadOnlyDictionary<long, string?> forcedPairings,
        bool replaceWholeAlbum,
        string? albumName,
        bool copyCover,
        string confirmedKey,
        CancellationToken cancellationToken)
    {
        Result<AlbumReplacementOutcome> result;
        IDisposable? lease = null;

        try
        {
            if (import.UpdateInProgress || !libraryWriteGate.TryEnter(out lease))
                return Result<AlbumReplacementOutcome>.Fail(new ConflictError("album.replace.busy", "A library import or another change is running."));

            result = await ApplyLockedAsync(albumId, ripFolder, forcedPairings, replaceWholeAlbum, albumName, copyCover, confirmedKey, cancellationToken);
        }
        finally
        {
            lease?.Dispose();
        }

        if (result.IsSuccess && result.Value.Applied)
            import.Start(0);

        return result;
    }

    private async Task<Result<AlbumReplacementOutcome>> ApplyLockedAsync(
        long albumId,
        string ripFolder,
        IReadOnlyDictionary<long, string?> forcedPairings,
        bool replaceWholeAlbum,
        string? albumName,
        bool copyCover,
        string confirmedKey,
        CancellationToken cancellationToken)
    {
        Result<Built> built = await BuildAsync(albumId, ripFolder, forcedPairings, replaceWholeAlbum, null, albumName, cancellationToken);

        if (built.IsFailure)
            return Result<AlbumReplacementOutcome>.Fail(built.Errors);

        ReplaceAlbumPlan plan = built.Value.Plan;

        if (plan.Blockers.Count > 0)
            return Result<AlbumReplacementOutcome>.Fail(new ConflictError("album.replace.blocked", $"The replacement is blocked: {string.Join(", ", plan.Blockers.Select(b => b.Kind))}."));

        if (!string.Equals(built.Value.Key, confirmedKey, StringComparison.Ordinal))
            return Result<AlbumReplacementOutcome>.Fail(new ConflictError("album.replace.plan_changed", $"The replacement of album {albumId} changed since the confirmation."));

        if (copyCover && plan.TargetFolder.Length > 0 && await coverReader.FindRipCoverAsync(ripFolder, cancellationToken) is { } ripCover)
            plan = plan with { Cover = new CoverCopy(ripCover.Path, plan.TargetFolder) };

        StopPlaybackWhenInUse(albumId);

        ReplaceAlbumResult outcome = await runner.ApplyAsync(plan, cancellationToken);

        if (!outcome.Applied)
            return Result<AlbumReplacementOutcome>.Fail(new OperationError("album.replace.failed", outcome.Error ?? "The replacement failed."));

        return Result<AlbumReplacementOutcome>.Ok(new AlbumReplacementOutcome(true, outcome.Warnings));
    }

    private async Task<Result<Built>> BuildAsync(
        long albumId,
        string ripFolder,
        IReadOnlyDictionary<long, string?> forcedPairings,
        bool replaceWholeAlbum,
        RipFolderContent? cachedRips,
        string? albumName,
        CancellationToken cancellationToken)
    {
        LibraryAlbum? album = await repository.GetAlbumAsync(albumId, cancellationToken);

        if (album is null)
            return Result<Built>.Fail(new NotFoundError("album.not_found", $"Album {albumId} was not found."));

        RipFolderContent content = cachedRips ?? await ripReader.ReadAsync(ripFolder, cancellationToken);
        IReadOnlyList<string> roots = await GetLibraryRootsAsync();
        ReplacePlanOptions planOptions = new(AllowLowerQuality: true, forcedPairings, roots) { ReplaceWholeAlbum = replaceWholeAlbum };
        ReplaceAlbumPlan plan = ReplaceAlbumPlanner.Plan(ripFolder, content.Rips, album, fileSystem.FileExists, planOptions);
        string key = ReplaceAlbumPlanner.PlanKey(plan);

        if (!string.IsNullOrWhiteSpace(albumName))
            plan = plan.WithAlbumName(albumName.Trim());

        List<ReplaceBlocker> extra = [];

        if (content.CaptureInProgress)
            extra.Add(new ReplaceBlocker(EReplaceBlocker.RipCaptureInProgress));

        if (content.Unreadable.Count > 0)
            extra.Add(new ReplaceBlocker(EReplaceBlocker.UnreadableRipFiles, string.Join(", ", content.Unreadable)));

        if (plan.AlbumKeyChanges && await repository.IsAlbumNameTakenAsync(albumId, plan.NewAlbumName, cancellationToken))
            extra.Add(new ReplaceBlocker(EReplaceBlocker.AlbumNameTaken, plan.NewAlbumName));

        if (extra.Count > 0)
            plan = plan with { Blockers = [.. plan.Blockers, .. extra] };

        return Result<Built>.Ok(new Built(plan, content, key));
    }

    private async Task<CoverChoice?> GetCoverChoiceAsync(string ripFolder, string targetFolder, CancellationToken cancellationToken)
    {
        if (targetFolder.Length == 0 || await coverReader.FindRipCoverAsync(ripFolder, cancellationToken) is not { } rip)
            return null;

        AlbumCover? current = albumPicture.PictureFileExists(targetFolder)
            ? await coverReader.ReadAsync(albumPicture.GetPictureFile(targetFolder), cancellationToken)
            : null;

        return new CoverChoice(rip, current);
    }

    private async Task<IReadOnlyList<string>> GetLibraryRootsAsync()
    {
        List<string> roots = [];

        foreach (string token in options.LibraryTokens)
            roots.AddRange(await folderResolver.GetPathFromTokenAsync(token));

        return roots;
    }

    private void StopPlaybackWhenInUse(long albumId)
    {
        bool currentInAlbum = playerService.CurrentTrack?.AlbumId == albumId;
        bool nextInAlbum = playerService.GetQueue().FirstOrDefault()?.AlbumId == albumId;

        if (currentInAlbum || nextInAlbum)
            playerService.Stop(true);
    }

    private static IEnumerable<long> AfterBitrates(ReplaceAlbumPlan plan)
    {
        return plan.KeptTracks.Select(t => t.Bitrate)
            .Concat(plan.Replacements.Select(r => (long)r.Rip.Bitrate))
            .Concat(plan.Additions.Select(a => (long)a.Rip.Bitrate));
    }

    private static BitrateRange BitrateOf(IEnumerable<long> bitsPerSecond)
    {
        List<long> values = bitsPerSecond.ToList();

        return values.Count == 0 ? new BitrateRange(0, 0) : new BitrateRange(values.Min() / 1000, values.Max() / 1000);
    }

    private sealed record Built(ReplaceAlbumPlan Plan, RipFolderContent Rips, string Key);
}