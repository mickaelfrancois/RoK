using Moq;
using Rok.Application.Interfaces.Repositories;
using Rok.Domain.Enums;
using Rok.Import;

namespace Rok.ImportTests;

public class TrackImportTests
{
    [Fact(DisplayName = "GetFromCache should return null for empty music file path")]
    public void GetFromCache_ShouldReturnNull_ForEmptyMusicFilePath()
    {
        // Arrange
        TrackImport import = new(Mock.Of<ITrackRepository>());

        // Act & Assert
        Assert.Null(import.GetFromCache(""));
    }

    [Fact(DisplayName = "LoadCache should index tracks case-insensitively by music file path")]
    public async Task LoadCache_ShouldIndexTracks_CaseInsensitively_ByMusicFilePath()
    {
        // Arrange
        List<TrackEntity> tracks = new()
        {
            new() { Id = 1, Title = "t1", MusicFile = @"C:\music\Song.mp3" }
        };
        Mock<ITrackRepository> repository = new();
        repository.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(tracks);
        TrackImport import = new(repository.Object);

        // Act
        await import.LoadCacheAsync();

        // Assert
        Assert.Equal(1, import.CountInCache);
        Assert.NotNull(import.GetFromCache(@"c:\music\song.mp3"));
    }

    [Fact(DisplayName = "CreateAsync should add track to repository and store it in the cache")]
    public async Task CreateAsync_ShouldAddTrackToRepository_AndStoreItInCache()
    {
        // Arrange
        Mock<ITrackRepository> repository = new();
        repository.Setup(r => r.AddAsync(It.IsAny<TrackEntity>(), It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(1);
        TrackImport import = new(repository.Object);
        TrackEntity track = new() { Id = 1, Title = "new", MusicFile = @"C:\music\new.mp3" };

        // Act
        TrackEntity? created = await import.CreateAsync(track);

        // Assert
        Assert.Same(track, created);
        Assert.Equal(1, import.CreatedCount);
        Assert.Same(track, import.GetFromCache(@"C:\music\new.mp3"));
    }

    [Fact(DisplayName = "get_cached_tracks_of_album_returns_only_that_album")]
    public async Task GetCachedTracksOfAlbum_ShouldReturnOnlyTracksOfThatAlbum()
    {
        // Arrange
        List<TrackEntity> tracks = new()
        {
            new() { Id = 1, Title = "a", MusicFile = @"C:\m\a.mp3", AlbumId = 5 },
            new() { Id = 2, Title = "b", MusicFile = @"C:\m\b.mp3", AlbumId = 5 },
            new() { Id = 3, Title = "c", MusicFile = @"C:\m\c.mp3", AlbumId = 6 }
        };
        Mock<ITrackRepository> repository = new();
        repository.Setup(r => r.GetAllAsync(It.IsAny<RepositoryConnectionKind>())).ReturnsAsync(tracks);
        TrackImport import = new(repository.Object);
        await import.LoadCacheAsync();

        // Act
        List<TrackEntity> result = import.GetCachedTracksOfAlbum(5).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, t => Assert.Equal(5, t.AlbumId));
        Assert.Empty(import.GetCachedTracksOfAlbum(99));
    }

    [Fact(DisplayName = "load_cache_reads_the_pending_fields_by_track_and_reload_replaces_them")]
    public async Task LoadCache_ShouldReadPendingFields_AndReplaceThemOnReload()
    {
        // Arrange
        Mock<ITrackRepository> repository = new();
        repository.SetupSequence(r => r.GetPendingTagWritesAsync(It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync([new PendingTagWrite(1, ETagWriteFields.Album | ETagWriteFields.Disc)])
            .ReturnsAsync([]);
        TrackImport import = new(repository.Object);

        // Act
        await import.LoadCacheAsync();
        ETagWriteFields loaded = import.GetPendingFields(1);
        ETagWriteFields other = import.GetPendingFields(2);

        await import.LoadCacheAsync();
        ETagWriteFields reloaded = import.GetPendingFields(1);

        // Assert
        Assert.Equal(ETagWriteFields.Album | ETagWriteFields.Disc, loaded);
        Assert.Equal(ETagWriteFields.None, other);
        Assert.Equal(ETagWriteFields.None, reloaded);
    }

    [Fact(DisplayName = "load_cache_treats_a_null_pending_list_as_empty")]
    public async Task LoadCache_NullPendingList_ShouldReportNoPendingFields()
    {
        // Arrange
        Mock<ITrackRepository> repository = new();
        repository.Setup(r => r.GetPendingTagWritesAsync(It.IsAny<RepositoryConnectionKind>()))
            .ReturnsAsync((IEnumerable<PendingTagWrite>)null!);
        TrackImport import = new(repository.Object);

        // Act
        await import.LoadCacheAsync();

        // Assert
        Assert.Equal(ETagWriteFields.None, import.GetPendingFields(1));
    }

    [Fact(DisplayName = "UpdateTrackAsync should delegate to repository UpdateImportedFieldsAsync")]
    public async Task UpdateTrackAsync_ShouldDelegateToRepository_UpdateImportedFieldsAsync()
    {
        // Arrange
        Mock<ITrackRepository> repository = new();
        TrackImport import = new(repository.Object);
        TrackEntity track = new() { Id = 2, Title = "updated" };

        // Act
        await import.UpdateTrackAsync(track);

        // Assert
        repository.Verify(r => r.UpdateImportedFieldsAsync(track, RepositoryConnectionKind.Background), Times.Once);
    }

    [Fact(DisplayName = "UpdateTrackFileDateAsync should forward the call to the repository")]
    public async Task UpdateTrackFileDateAsync_ShouldForwardCall_ToRepository()
    {
        // Arrange
        Mock<ITrackRepository> repository = new();
        TrackImport import = new(repository.Object);
        DateTime fileDate = new(2024, 5, 1);

        // Act
        await import.UpdateTrackFileDateAsync(7, fileDate);

        // Assert
        repository.Verify(r => r.UpdateFileDateAsync(7, fileDate, RepositoryConnectionKind.Background), Times.Once);
    }

    [Fact(DisplayName = "UpdateTrackFileDateAsync should throw when track id is not greater than zero")]
    public Task UpdateTrackFileDateAsync_ShouldThrow_WhenTrackIdIsNotGreaterThanZero()
    {
        // Arrange
        TrackImport import = new(Mock.Of<ITrackRepository>());

        // Act & Assert
        return Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => import.UpdateTrackFileDateAsync(0, DateTime.UtcNow));
    }
}