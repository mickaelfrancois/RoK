using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Infrastructure.LibraryHealth;
using Rok.Infrastructure.Tag;
using Rok.Infrastructure.UnitTests.TestData;

namespace Rok.Infrastructure.UnitTests.LibraryHealth;

public sealed class AlbumReplacementExecutorTests : IDisposable
{
    private const string ArtistName = "Library Artist";
    private const string GenreName = "Punk";
    private const string NewAlbumName = "Library Album";

    private readonly DirectoryInfo _tempDir = Directory.CreateTempSubdirectory("AlbumReplacementExecutorTests_");
    private readonly Mock<IRecycleBin> _recycleBin = new();
    private readonly Mock<IAlbumReplacementRepository> _repository = new();
    private readonly AlbumReplacementRunner _runner;
    private readonly RipFolderReader _reader;
    private readonly string _libraryFolder;
    private readonly string _ripFolder;

    public AlbumReplacementExecutorTests()
    {
        TagService tagService = new(NullLogger<TagService>.Instance);
        _recycleBin.Setup(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RecycleResult(true, 0, false));
        _runner = new AlbumReplacementRunner(new AlbumReplacementExecutor(tagService, _recycleBin.Object, TimeProvider.System), _repository.Object);
        _reader = new RipFolderReader(tagService);
        _libraryFolder = Directory.CreateDirectory(Path.Combine(_tempDir.FullName, "library")).FullName;
        _ripFolder = Directory.CreateDirectory(Path.Combine(_tempDir.FullName, "rip")).FullName;
    }

    public void Dispose() => _tempDir.Delete(recursive: true);

    [Fact(DisplayName = "apply_should_place_tagged_files_and_recycle_the_old_ones")]
    public async Task ApplyAsync_ShouldPlaceTaggedFilesAndRecycleTheOldOnes()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string ripFile = CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song (Live)", "Rip Artist", "Rock", "Rip album");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile);

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        string destination = plan.Replacements[0].Destination;
        Assert.True(result.Applied);
        Assert.Empty(result.Warnings);
        Assert.True(File.Exists(destination));
        Assert.False(File.Exists(oldFile));
        Assert.False(Directory.Exists(_ripFolder));
        Assert.True(File.Exists(Path.Combine(_ripFolder + RipFolderMarker.ImportedMarker, Path.GetFileName(ripFile))));
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(oldFile + ".rokold", It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.RecordAsync(plan, It.IsAny<CancellationToken>()), Times.Once);

        using TagLib.File tagged = TagLib.File.Create(destination);
        Assert.Equal([ArtistName], tagged.Tag.Performers);
        Assert.Equal([GenreName], tagged.Tag.Genres);
        Assert.Equal(NewAlbumName, tagged.Tag.Album);
        Assert.Equal("Song", tagged.Tag.Title);
        Assert.Empty(Directory.EnumerateFiles(_libraryFolder, "~rok-replace-*"));
    }

    [Fact(DisplayName = "apply_should_restore_every_file_when_the_database_record_fails")]
    public async Task ApplyAsync_ShouldRestoreEveryFile_WhenTheDatabaseRecordFails()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        long oldLength = new FileInfo(oldFile).Length;
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile);
        _repository.Setup(r => r.RecordAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("database failure"));

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.False(result.Applied);
        Assert.Contains("database failure", result.Error);
        Assert.DoesNotContain("ROLLBACK INCOMPLETE", result.Error);
        Assert.Equal(oldLength, new FileInfo(oldFile).Length);
        Assert.Equal([oldFile], Directory.EnumerateFiles(_libraryFolder).ToArray());
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "apply_should_move_nothing_and_skip_the_database_when_a_rip_file_is_unreadable")]
    public async Task ApplyAsync_ShouldMoveNothing_WhenARipFileIsUnreadable()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string brokenRip = Path.Combine(_ripFolder, "broken.flac");
        await File.WriteAllTextAsync(brokenRip, "not audio");
        ReplaceAlbumPlan plan = BuildPlan(oldFile, new RipFile(brokenRip, "Song", 1, 2, 128000, "Rip Artist", "Rip album"));

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.False(result.Applied);
        Assert.Equal([oldFile], Directory.EnumerateFiles(_libraryFolder).ToArray());
        _repository.Verify(r => r.RecordAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [MediaFoundationEncoderFact(AudioFixtureFormat.Mp3, DisplayName = "apply_should_write_the_genre_as_text_without_touching_the_numeric_genres_switch")]
    public async Task ApplyAsync_ShouldWriteTheGenreAsText_WithoutTouchingTheNumericGenresSwitch()
    {
        bool numericGenresBefore = TagLib.Id3v2.Tag.UseNumericGenres;
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.mp3"), AudioFixtureFormat.Mp3, "Old title", "Library Artist", GenreName, "Old album");
        CreateAudio(Path.Combine(_ripFolder, "rip.mp3"), AudioFixtureFormat.Mp3, "Song", "Rip Artist", "Rock", "Rip album");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile);

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.True(result.Applied);
        Assert.Equal(numericGenresBefore, TagLib.Id3v2.Tag.UseNumericGenres);

        using TagLib.File tagged = TagLib.File.Create(plan.Replacements[0].Destination);
        TagLib.Id3v2.Tag id3v2 = Assert.IsType<TagLib.Id3v2.Tag>(tagged.GetTag(TagLib.TagTypes.Id3v2, false));
        Assert.Equal([GenreName], TagLib.Id3v2.TextInformationFrame.Get(id3v2, "TCON", false).Text);
    }

    [Fact(DisplayName = "apply_should_copy_the_rip_lyrics_and_recycle_the_old_ones")]
    public async Task ApplyAsync_ShouldCopyTheRipLyrics_AndRecycleTheOldOnes()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string oldLyrics = Path.Combine(_libraryFolder, "old.lrc");
        await File.WriteAllTextAsync(oldLyrics, "old lyrics");
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "rip.lrc"), "rip lyrics");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile);

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        string target = Path.ChangeExtension(plan.Replacements[0].Destination, ".lrc");
        Assert.True(result.Applied);
        Assert.Equal("rip lyrics", await File.ReadAllTextAsync(target));
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(oldLyrics, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "apply_should_rename_the_old_lyrics_when_the_rip_has_none")]
    public async Task ApplyAsync_ShouldRenameTheOldLyrics_WhenTheRipHasNone()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string oldLyrics = Path.Combine(_libraryFolder, "old.lrc");
        await File.WriteAllTextAsync(oldLyrics, "old lyrics");
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile);

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        string target = Path.ChangeExtension(plan.Replacements[0].Destination, ".lrc");
        Assert.True(result.Applied);
        Assert.Equal("old lyrics", await File.ReadAllTextAsync(target));
        Assert.False(File.Exists(oldLyrics));
    }

    [Fact(DisplayName = "apply_should_copy_the_rip_cover_and_recycle_the_old_one_when_asked")]
    public async Task ApplyAsync_ShouldCopyTheRipCover_AndRecycleTheOldOne_WhenAsked()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string oldCover = Path.Combine(_libraryFolder, "cover.png");
        await File.WriteAllTextAsync(oldCover, "old cover");
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        string ripCover = Path.Combine(_ripFolder, "Folder.JPEG");
        await File.WriteAllTextAsync(ripCover, "rip cover");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile) with { Cover = new CoverCopy(ripCover, _libraryFolder) };

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.True(result.Applied);
        Assert.Empty(result.Warnings);
        Assert.Equal("rip cover", await File.ReadAllTextAsync(Path.Combine(_libraryFolder, "cover.jpg")));
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(oldCover, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "apply_should_keep_the_cover_when_the_rip_cover_is_not_asked")]
    public async Task ApplyAsync_ShouldKeepTheCover_WhenTheRipCoverIsNotAsked()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string oldCover = Path.Combine(_libraryFolder, "cover.jpg");
        await File.WriteAllTextAsync(oldCover, "old cover");
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "cover.jpg"), "rip cover");
        ReplaceAlbumPlan plan = await BuildPlanAsync(oldFile);

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.True(result.Applied);
        Assert.Equal("old cover", await File.ReadAllTextAsync(oldCover));
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(oldCover, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "find_rip_cover_should_prefer_cover_then_folder_then_front")]
    public async Task FindRipCoverFile_ShouldPreferCoverThenFolderThenFront()
    {
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "front.png"), "front");
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "folder.jpg"), "folder");
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "back.jpg"), "back");

        string? found = CoverReader.FindRipCoverFile(_ripFolder);

        Assert.Equal(Path.Combine(_ripFolder, "folder.jpg"), found);
    }

    [Fact(DisplayName = "mark_imported_should_add_a_time_stamp_when_the_name_is_taken")]
    public void MarkImported_ShouldAddATimeStamp_WhenTheNameIsTaken()
    {
        Directory.CreateDirectory(_ripFolder + RipFolderMarker.ImportedMarker);

        string? marked = RipFolderMarker.MarkImported(_ripFolder, new DateTime(2026, 12, 6, 14, 30, 0));

        Assert.Equal(Path.Combine(_tempDir.FullName, "rip 20261206-143000" + RipFolderMarker.ImportedMarker), marked);
        Assert.True(Directory.Exists(marked));
        Assert.False(Directory.Exists(_ripFolder));
    }

    [Fact(DisplayName = "read_should_list_audio_files_and_report_the_unreadable_ones")]
    public async Task ReadAsync_ShouldListAudioFiles_AndReportTheUnreadableOnes()
    {
        CreateAudio(Path.Combine(_ripFolder, "good.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "broken.mp3"), "not audio");
        await File.WriteAllTextAsync(Path.Combine(_ripFolder, "notes.txt"), "ignored");

        RipFolderContent content = await _reader.ReadAsync(_ripFolder);

        RipFile rip = Assert.Single(content.Rips);
        Assert.Equal("Song", rip.Title);
        Assert.Equal(["broken.mp3"], content.Unreadable);
    }

    [Fact(DisplayName = "apply_whole_album_should_recycle_the_removed_track_and_its_lyrics_and_free_its_name")]
    public async Task ApplyAsync_WholeAlbum_ShouldRecycleTheRemovedTrack()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string removedFile = CreateAudio(Path.Combine(_libraryFolder, "01 - Song.flac"), AudioFixtureFormat.Flac, "Extra", "Library Artist", GenreName, "Old album");
        string removedLyrics = Path.Combine(_libraryFolder, "01 - Song.lrc");
        await File.WriteAllTextAsync(removedLyrics, "removed lyrics");
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        ReplaceAlbumPlan plan = WithRemoved(await BuildPlanAsync(oldFile), removedFile);

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.True(result.Applied);
        Assert.Empty(result.Warnings);
        Assert.Equal(removedFile, plan.Replacements[0].Destination);
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(removedFile + ".rokold", It.IsAny<CancellationToken>()), Times.Once);
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(removedLyrics, It.IsAny<CancellationToken>()), Times.Once);

        using TagLib.File placed = TagLib.File.Create(removedFile);
        Assert.Equal("Song", placed.Tag.Title);
    }

    [Fact(DisplayName = "apply_whole_album_should_restore_the_removed_track_when_the_database_record_fails")]
    public async Task ApplyAsync_WholeAlbum_ShouldRestoreTheRemovedTrack_WhenTheDatabaseRecordFails()
    {
        string oldFile = CreateAudio(Path.Combine(_libraryFolder, "old.flac"), AudioFixtureFormat.Flac, "Old title", "Library Artist", GenreName, "Old album");
        string removedFile = CreateAudio(Path.Combine(_libraryFolder, "extra.flac"), AudioFixtureFormat.Flac, "Extra", "Library Artist", GenreName, "Old album");
        CreateAudio(Path.Combine(_ripFolder, "rip.flac"), AudioFixtureFormat.Flac, "Song", "Rip Artist", "Rock", "Rip album");
        ReplaceAlbumPlan plan = WithRemoved(await BuildPlanAsync(oldFile), removedFile);
        _repository.Setup(r => r.RecordAsync(It.IsAny<ReplaceAlbumPlan>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("database failure"));

        ReplaceAlbumResult result = await _runner.ApplyAsync(plan);

        Assert.False(result.Applied);
        Assert.DoesNotContain("ROLLBACK INCOMPLETE", result.Error);
        Assert.Equal(new[] { oldFile, removedFile }.Order(StringComparer.OrdinalIgnoreCase), Directory.EnumerateFiles(_libraryFolder).Order(StringComparer.OrdinalIgnoreCase));
        _recycleBin.Verify(r => r.SendToRecycleBinAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ReplaceAlbumPlan WithRemoved(ReplaceAlbumPlan plan, string removedFile)
    {
        LibraryTrack removed = new(2, "Extra", 2, 2, 128000, removedFile, ArtistName, GenreName);

        return plan with { Album = plan.Album! with { Tracks = [.. plan.Album.Tracks, removed] }, ReplacesWholeAlbum = true, RemovedTracks = [removed] };
    }

    private async Task<ReplaceAlbumPlan> BuildPlanAsync(string oldFile)
    {
        RipFolderContent content = await _reader.ReadAsync(_ripFolder);

        return BuildPlan(oldFile, content.Rips[0]);
    }

    private ReplaceAlbumPlan BuildPlan(string oldFile, RipFile rip)
    {
        LibraryTrack track = new(1, "Song", 1, 2, 128000, oldFile, ArtistName, GenreName);
        LibraryAlbum album = new(1, NewAlbumName, ArtistName, GenreName, false, [track]);
        string destination = Path.Combine(_libraryFolder, "01 - Song" + Path.GetExtension(rip.Path));
        TrackReplacement replacement = new(rip, track, destination, 1, false);

        return new ReplaceAlbumPlan(_ripFolder, album, _libraryFolder, NewAlbumName, [replacement], [], [], [], []);
    }

    private string CreateAudio(string path, AudioFixtureFormat format, string title, string artist, string genre, string album)
    {
        string scratch = Directory.CreateDirectory(Path.Combine(_tempDir.FullName, "scratch", Guid.NewGuid().ToString("N"))).FullName;
        string created = AudioFixtureFactory.Create(scratch, format);
        File.Move(created, path);

        using (TagLib.File file = TagLib.File.Create(path))
        {
            file.Tag.Title = title;
            file.Tag.Performers = [artist];
            file.Tag.Genres = [genre];
            file.Tag.Album = album;
            file.Tag.Track = 1;
            file.Save();
        }

        return path;
    }
}