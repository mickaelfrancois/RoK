using Rok.Application.Dto;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;

namespace Rok.Infrastructure.UnitTests.Integration;

/// <summary>
/// Resumes a half-done genre change on a track that has no album, through the real request handler, services, repositories and audio files.
/// Before the fix the resume skipped such a track: its pending write stayed forever and its file kept the old genre.
/// </summary>
public sealed class PendingWriteWithoutAlbumResumeTests
{
    private const string NewGenreName = "Hard Rock";

    [Fact(DisplayName = "resume_genre_writes_a_track_without_album_and_clears_its_pending_row")]
    public async Task ResumeGenre_TrackWithoutAlbum_ShouldWriteTheFileAndClearTheRow()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long genreId = harness.GenreId(AlbumTagWriteHarness.OldGenre);
        long trackId = harness.TrackId(AlbumTagWriteHarness.SecondFile);
        harness.FailWritesTo(AlbumTagWriteHarness.SecondFile);

        GenreRenameOutcome partial = await harness.RenameGenreAsync(genreId, NewGenreName);
        harness.StopFailingWrites();
        harness.Execute("UPDATE Tracks SET albumId = NULL WHERE id = @trackId", new { trackId });

        // Positive control: the track has no album, a pending row, and its file still carries the old genre.
        Assert.Equal(EArtistRenameState.Partial, partial.Write.State);
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @trackId AND albumId IS NULL", new { trackId }));
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM PendingTagWrites WHERE trackId = @trackId", new { trackId }));
        Assert.Equal(AlbumTagWriteHarness.OldGenre, harness.ReadFile(AlbumTagWriteHarness.SecondFile).Genre);

        // Act
        AlbumTagWriteOutcome resumed = await harness.ResumeGenreAsync(genreId);

        // Assert
        Assert.Equal(EArtistRenameState.Completed, resumed.State);
        Assert.Equal(NewGenreName, harness.ReadFile(AlbumTagWriteHarness.SecondFile).Genre);
        Assert.Equal(0, harness.PendingCount());
    }

    [Fact(DisplayName = "resume_artist_writes_a_track_without_album_and_clears_its_pending_row")]
    public async Task ResumeArtist_TrackWithoutAlbum_ShouldWriteTheFileAndClearTheRow()
    {
        // Arrange
        using AlbumTagWriteHarness harness = new(AlbumTagWriteHarness.CreateFlac);
        await harness.ImportTwiceAsync();
        long artistId = harness.ArtistId(AlbumTagWriteHarness.OldArtist);
        long trackId = harness.TrackId(AlbumTagWriteHarness.SecondFile);
        harness.FailWritesTo(AlbumTagWriteHarness.SecondFile);

        AlbumTagWriteOutcome partial = await harness.EditArtistGenreAsync(artistId, NewGenreName);
        harness.StopFailingWrites();
        harness.Execute("UPDATE Tracks SET albumId = NULL WHERE id = @trackId", new { trackId });

        // Positive control: the track has no album, a pending row, and its file still carries the old genre.
        Assert.Equal(EArtistRenameState.Partial, partial.State);
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM Tracks WHERE id = @trackId AND albumId IS NULL", new { trackId }));
        Assert.Equal(1, harness.Scalar<int>("SELECT COUNT(*) FROM PendingTagWrites WHERE trackId = @trackId", new { trackId }));
        Assert.Equal(1, await harness.PendingCountOfArtistAsync(artistId));
        Assert.Equal(AlbumTagWriteHarness.OldGenre, harness.ReadFile(AlbumTagWriteHarness.SecondFile).Genre);

        // Act
        AlbumTagWriteOutcome resumed = await harness.ResumeArtistAsync(artistId);

        // Assert
        Assert.Equal(EArtistRenameState.Completed, resumed.State);
        Assert.Equal(NewGenreName, harness.ReadFile(AlbumTagWriteHarness.SecondFile).Genre);
        Assert.Equal(0, harness.PendingCount());
        Assert.Equal(0, await harness.PendingCountOfArtistAsync(artistId));
    }
}