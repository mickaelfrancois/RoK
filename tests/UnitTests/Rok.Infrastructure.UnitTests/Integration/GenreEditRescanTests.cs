using System.Globalization;
using Rok.Application.Dto;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Rename;
using Rok.Infrastructure.UnitTests.TestData;

namespace Rok.Infrastructure.UnitTests.Integration;

/// <summary>
/// Renames or merges a genre through the genre services, then runs the real library import again and checks that the rescan leaves the database as the edit left it.
/// </summary>
public sealed class GenreEditRescanTests
{
    private const string NewGenreName = "Hard Rock";
    private const string NeighbourRetitled = "Neighbour retitled by another reader";
    private const string RetitledByAnotherReader = "Retitled by another reader";

    [Fact(DisplayName = "rename_genre_then_rescan_changes_nothing_flac")]
    public async Task Rescan_AfterRenameFlac_ShouldChangeNothing()
    {
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);

        await AssertRenameThenRescanAsync(harness, genreFromArtist: false);
    }

    [MediaFoundationEncoderFact(AudioFixtureFormat.Mp3, DisplayName = "rename_genre_then_rescan_changes_nothing_mp3")]
    public async Task Rescan_AfterRenameMp3_ShouldChangeNothing()
    {
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateMp3);

        await AssertRenameThenRescanAsync(harness, genreFromArtist: false);
    }

    [Fact(DisplayName = "rename_genre_then_rescan_changes_nothing_when_tracks_take_the_genre_of_their_artist")]
    public async Task Rescan_AfterRenameWithArtistGenreOption_ShouldChangeNothing()
    {
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac, importTrackWithArtistGenre: true);

        await AssertRenameThenRescanAsync(harness, genreFromArtist: true);
    }

    [Fact(DisplayName = "merge_genre_then_rescan_never_recreates_the_source_flac")]
    public async Task Rescan_AfterMergeFlac_ShouldNeverRecreateTheSource()
    {
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);

        await AssertMergeThenRescanAsync(harness);
    }

    [MediaFoundationEncoderFact(AudioFixtureFormat.Mp3, DisplayName = "merge_genre_then_rescan_never_recreates_the_source_mp3")]
    public async Task Rescan_AfterMergeMp3_ShouldNeverRecreateTheSource()
    {
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateMp3);

        await AssertMergeThenRescanAsync(harness);
    }

    [Fact(DisplayName = "rescan_after_a_partial_rename_never_recreates_the_old_genre")]
    public async Task Rescan_AfterPartialRename_ShouldNeverRecreateTheOldGenre()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long genreId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long failedId = harness.TrackId(AlbumTagWriteHarness.SecondFile);
        int genreCount = harness.Scalar<int>("SELECT COUNT(*) FROM Genres");
        harness.FailWritesTo(AlbumTagWriteHarness.SecondFile);

        // Act
        GenreRenameOutcome partial = await harness.RenameGenreAsync(genreId, NewGenreName);
        WriteSnapshot afterIncident = harness.TakeSnapshot();
        harness.Retitle(AlbumTagWriteHarness.SecondFile, RetitledByAnotherReader, 2);
        ImportStatisticsDto rescan = await harness.ImportAsync();
        WriteSnapshot afterRescan = harness.TakeSnapshot();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, partial.Write.State);
        Assert.Equal(AlbumTagWriteHarness.SecondFile, Path.GetFileNameWithoutExtension(Assert.Single(partial.Write.Failures).FilePath));
        Assert.Equal(1, harness.PendingCount());
        Assert.Equal(AlbumTagWriteHarness.OldGenre, harness.ReadFile(AlbumTagWriteHarness.SecondFile).Genre);
        Assert.Equal(NewGenreName, harness.ReadFile(AlbumTagWriteHarness.FirstFile).Genre);

        // Positive control: the file still to write was changed by another reader, so the import reads it again, with the old genre in its tag.
        Assert.Equal(RetitledByAnotherReader, afterRescan.Value("Tracks", failedId, "title"));
        Assert.Equal(1, rescan.TracksUpdated);
        AssertNothingRecreated(rescan);

        // The file still to write is read with the database values: the old genre does not come back.
        Assert.Equal(genreCount, afterRescan.Rows("Genres").Count);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Genres WHERE name = @name COLLATE NOCASE", new { name = AlbumTagWriteHarness.OldGenre }));
        Assert.Equal(NewGenreName, afterRescan.Value("Genres", genreId, "name"));
        Assert.Equal(genreId.ToString(CultureInfo.InvariantCulture), afterRescan.Value("Tracks", failedId, "genreId"));
        Assert.Equal(1, harness.PendingCount());
        harness.AssertCountersMatchTracks();
        AlbumTagWriteHarness.AssertSameExceptTouched(afterIncident, afterRescan, failedId);
    }

    [Fact(DisplayName = "resume_after_a_partial_rename_completes_and_next_rescan_is_neutral")]
    public async Task Resume_AfterPartialRename_ShouldCompleteAndTheNextRescanBeNeutral()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long genreId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long failedId = harness.TrackId(AlbumTagWriteHarness.SecondFile);
        harness.FailWritesTo(AlbumTagWriteHarness.SecondFile);

        GenreRenameOutcome partial = await harness.RenameGenreAsync(genreId, NewGenreName);
        harness.Touch(AlbumTagWriteHarness.SecondFile, 2);
        await harness.ImportAsync();
        harness.StopFailingWrites();

        // Act
        AlbumTagWriteOutcome resumed = await harness.ResumeGenreAsync(genreId);
        WriteSnapshot afterResume = harness.TakeSnapshot();
        harness.Retitle(AlbumTagWriteHarness.SecondFile, RetitledByAnotherReader, 4);
        ImportStatisticsDto finalRescan = await harness.ImportAsync();
        WriteSnapshot final = harness.TakeSnapshot();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, partial.Write.State);
        Assert.Equal(EArtistRenameState.Completed, resumed.State);
        Assert.Equal(0, harness.PendingCount());
        Assert.Equal(NewGenreName, harness.ReadFile(AlbumTagWriteHarness.SecondFile).Genre);
        Assert.Equal(AlbumTagWriteHarness.OwnGenre, harness.ReadFile(AlbumTagWriteHarness.OwnGenreFile).Genre);

        // Positive control: the file written by the resume was changed by another reader and taken over.
        Assert.Equal(1, finalRescan.TracksUpdated);
        Assert.Equal(RetitledByAnotherReader, final.Value("Tracks", failedId, "title"));
        AssertNothingRecreated(finalRescan);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Genres WHERE name = @name COLLATE NOCASE", new { name = AlbumTagWriteHarness.OldGenre }));
        Assert.Equal(genreId.ToString(CultureInfo.InvariantCulture), final.Value("Tracks", failedId, "genreId"));
        harness.AssertCountersMatchTracks();
        AlbumTagWriteHarness.AssertSameExceptTouched(afterResume, final, failedId);
    }

    [Fact(DisplayName = "rescan_after_a_partial_merge_never_recreates_the_source_genre")]
    public async Task Rescan_AfterPartialMerge_ShouldNeverRecreateTheSourceGenre()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long sourceId = harness.GenreId(AlbumTagWriteHarness.OwnGenre);
        long targetId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long failedId = harness.TrackId(AlbumTagWriteHarness.OwnGenreFile);
        int genreCount = harness.Scalar<int>("SELECT COUNT(*) FROM Genres");
        harness.FailWritesTo(AlbumTagWriteHarness.OwnGenreFile);

        // Act
        GenreMergeOutcome partial = await harness.MergeGenresAsync(sourceId, targetId);
        WriteSnapshot afterIncident = harness.TakeSnapshot();
        harness.Retitle(AlbumTagWriteHarness.OwnGenreFile, RetitledByAnotherReader, 2);
        ImportStatisticsDto rescan = await harness.ImportAsync();
        WriteSnapshot afterRescan = harness.TakeSnapshot();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, partial.Write.State);
        Assert.Equal(targetId, partial.TargetId);
        Assert.Equal(1, harness.PendingCount());
        Assert.Equal(AlbumTagWriteHarness.OwnGenre, harness.ReadFile(AlbumTagWriteHarness.OwnGenreFile).Genre);

        // Positive control: the file still to write was changed by another reader, so the import reads it again, with the old genre in its tag.
        Assert.Equal(RetitledByAnotherReader, afterRescan.Value("Tracks", failedId, "title"));
        Assert.Equal(1, rescan.TracksUpdated);
        AssertNothingRecreated(rescan);

        // The file still to write is read with the database values: the source genre does not come back.
        Assert.Equal(genreCount - 1, afterRescan.Rows("Genres").Count);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Genres WHERE name = @name COLLATE NOCASE", new { name = AlbumTagWriteHarness.OwnGenre }));
        Assert.Equal(targetId.ToString(CultureInfo.InvariantCulture), afterRescan.Value("Tracks", failedId, "genreId"));
        Assert.Equal(1, harness.PendingCount());
        harness.AssertCountersMatchTracks();
        AlbumTagWriteHarness.AssertSameExceptTouched(afterIncident, afterRescan, failedId);
    }

    [Fact(DisplayName = "resume_after_a_partial_merge_completes_and_next_rescan_is_neutral")]
    public async Task Resume_AfterPartialMerge_ShouldCompleteAndTheNextRescanBeNeutral()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long sourceId = harness.GenreId(AlbumTagWriteHarness.OwnGenre);
        long targetId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long failedId = harness.TrackId(AlbumTagWriteHarness.OwnGenreFile);
        harness.FailWritesTo(AlbumTagWriteHarness.OwnGenreFile);

        GenreMergeOutcome partial = await harness.MergeGenresAsync(sourceId, targetId);
        harness.Touch(AlbumTagWriteHarness.OwnGenreFile, 2);
        await harness.ImportAsync();
        harness.StopFailingWrites();

        // Act
        AlbumTagWriteOutcome resumed = await harness.ResumeGenreAsync(targetId);
        WriteSnapshot afterResume = harness.TakeSnapshot();
        harness.Retitle(AlbumTagWriteHarness.OwnGenreFile, RetitledByAnotherReader, 4);
        ImportStatisticsDto finalRescan = await harness.ImportAsync();
        WriteSnapshot final = harness.TakeSnapshot();

        // Assert
        Assert.Equal(EArtistRenameState.Partial, partial.Write.State);
        Assert.Equal(EArtistRenameState.Completed, resumed.State);
        Assert.Equal(0, harness.PendingCount());
        Assert.Equal(AlbumTagWriteHarness.OldGenre, harness.ReadFile(AlbumTagWriteHarness.OwnGenreFile).Genre);

        // Positive control: the file written by the resume was changed by another reader and taken over.
        Assert.Equal(1, finalRescan.TracksUpdated);
        Assert.Equal(RetitledByAnotherReader, final.Value("Tracks", failedId, "title"));
        AssertNothingRecreated(finalRescan);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Genres WHERE name = @name COLLATE NOCASE", new { name = AlbumTagWriteHarness.OwnGenre }));
        Assert.Equal(targetId.ToString(CultureInfo.InvariantCulture), final.Value("Tracks", failedId, "genreId"));
        harness.AssertCountersMatchTracks();
        AlbumTagWriteHarness.AssertSameExceptTouched(afterResume, final, failedId);
    }

    private static async Task AssertRenameThenRescanAsync(AlbumTagWriteHarness harness, bool genreFromArtist)
    {
        // Arrange
        await harness.ImportTwiceAsync();
        long genreId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long neighbourId = harness.TrackId(AlbumTagWriteHarness.NeighbourFile);
        long ownGenreTrackId = harness.TrackId(AlbumTagWriteHarness.OwnGenreFile);
        int genreCount = harness.Scalar<int>("SELECT COUNT(*) FROM Genres");
        int renamedTrackCount = harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE genreId = @genreId", new { genreId });

        // Act
        GenreRenameOutcome outcome = await harness.RenameGenreAsync(genreId, NewGenreName);
        WriteSnapshot before = harness.TakeSnapshot();
        harness.Retitle(AlbumTagWriteHarness.NeighbourFile, NeighbourRetitled, 2);
        ImportStatisticsDto rescan = await harness.ImportAsync();
        WriteSnapshot after = harness.TakeSnapshot();

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.Write.State);
        Assert.Equal(0, harness.PendingCount());
        Assert.Equal(NewGenreName, before.Value("Genres", genreId, "name"));

        foreach (string file in new[] { AlbumTagWriteHarness.FirstFile, AlbumTagWriteHarness.SecondFile, AlbumTagWriteHarness.NeighbourFile, AlbumTagWriteHarness.ExistingFile, AlbumTagWriteHarness.OtherAlbumFile })
        {
            Assert.Equal(NewGenreName, harness.ReadFile(file).Genre);
        }

        Assert.Equal(genreFromArtist ? 0 : 1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE genreId <> @genreId", new { genreId }));

        // Positive control: the folder was processed again, so the neighbour changed by another reader was taken over.
        Assert.Equal(NeighbourRetitled, after.Value("Tracks", neighbourId, "title"));

        // With the genre of the artist given to every track, the import also reprocesses the track that has its own genre: that is how it behaves without any edit.
        long[] reprocessed = genreFromArtist ? [neighbourId, ownGenreTrackId] : [neighbourId];

        Assert.Equal(reprocessed.Length, rescan.TracksUpdated);
        AssertNothingRecreated(rescan);

        Assert.Equal(genreCount, after.Rows("Genres").Count);
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Genres WHERE name = @name COLLATE NOCASE", new { name = AlbumTagWriteHarness.OldGenre }));
        Assert.Equal(genreId, harness.GenreId(NewGenreName));
        Assert.Equal(renamedTrackCount, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE genreId = @genreId", new { genreId }));
        Assert.Equal(renamedTrackCount.ToString(CultureInfo.InvariantCulture), after.Value("Genres", genreId, "trackCount"));
        harness.AssertCountersMatchTracks();
        AlbumTagWriteHarness.AssertSameExceptTouched(before, after, reprocessed);
    }

    private static async Task AssertMergeThenRescanAsync(AlbumTagWriteHarness harness)
    {
        // Arrange
        await harness.ImportTwiceAsync();
        long sourceId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long targetId = harness.GenreId(AlbumTagWriteHarness.OwnGenre);
        long neighbourId = harness.TrackId(AlbumTagWriteHarness.NeighbourFile);
        long targetTrackId = harness.TrackId(AlbumTagWriteHarness.OwnGenreFile);
        int genreCount = harness.Scalar<int>("SELECT COUNT(*) FROM Genres");
        int trackCount = harness.Scalar<int>("SELECT COUNT(*) FROM Tracks");

        // Act
        GenreMergeOutcome outcome = await harness.MergeGenresAsync(sourceId, targetId);
        WriteSnapshot before = harness.TakeSnapshot();
        harness.Retitle(AlbumTagWriteHarness.NeighbourFile, NeighbourRetitled, 2);
        harness.Retitle(AlbumTagWriteHarness.OwnGenreFile, RetitledByAnotherReader, 2);
        ImportStatisticsDto rescan = await harness.ImportAsync();
        WriteSnapshot after = harness.TakeSnapshot();

        // Assert
        Assert.Equal(EArtistRenameState.Completed, outcome.Write.State);
        Assert.Equal(targetId, outcome.TargetId);
        Assert.Equal(0, harness.PendingCount());

        foreach (string file in AlbumTagWriteHarness.AlbumFiles.Append(AlbumTagWriteHarness.NeighbourFile).Append(AlbumTagWriteHarness.ExistingFile).Append(AlbumTagWriteHarness.OtherAlbumFile))
        {
            Assert.Equal(AlbumTagWriteHarness.OwnGenre, harness.ReadFile(file).Genre);
        }

        // Positive control: both folders were processed again, so the files changed by another reader were taken over.
        Assert.Equal(NeighbourRetitled, after.Value("Tracks", neighbourId, "title"));
        Assert.Equal(RetitledByAnotherReader, after.Value("Tracks", targetTrackId, "title"));
        Assert.Equal(2, rescan.TracksUpdated);
        AssertNothingRecreated(rescan);

        Assert.Equal(genreCount - 1, after.Rows("Genres").Count);
        Assert.False(after.Rows("Genres").ContainsKey(sourceId));
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Genres WHERE name = @name COLLATE NOCASE", new { name = AlbumTagWriteHarness.OldGenre }));
        Assert.Equal(targetId, harness.GenreId(AlbumTagWriteHarness.OwnGenre));
        Assert.Equal(trackCount, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE genreId = @targetId", new { targetId }));
        Assert.Equal(trackCount.ToString(CultureInfo.InvariantCulture), after.Value("Genres", targetId, "trackCount"));
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Albums WHERE genreId = @sourceId", new { sourceId }));
        Assert.Equal(0, harness.Scalar<int>("SELECT COUNT(*) FROM Artists WHERE genreId = @sourceId", new { sourceId }));
        harness.AssertCountersMatchTracks();
        AlbumTagWriteHarness.AssertSameExceptTouched(before, after, neighbourId, targetTrackId);
    }

    private static void AssertNothingRecreated(ImportStatisticsDto statistics)
    {
        Assert.Equal(0, statistics.TracksImported);
        Assert.Equal(0, statistics.AlbumsImported);
        Assert.Equal(0, statistics.ArtistsImported);
        Assert.Equal(0, statistics.GenresImported);
        Assert.Equal(0, statistics.TracksDeleted);
        Assert.Equal(0, statistics.AlbumsDeleted);
        Assert.Equal(0, statistics.ArtistsDeleted);
        Assert.Equal(0, statistics.GenresDeleted);
    }
}