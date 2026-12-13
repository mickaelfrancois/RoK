using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Options;
using Rok.Services;
using Rok.ViewModels.Options;

namespace Rok.PresentationTests.ViewModels.Options;

public class LibrarySettingsViewModelTests
{
    private readonly AppOptions _options = new();
    private readonly Mock<ILibraryFolderAccess> _access = new();
    private readonly Mock<IOptionsPrompts> _prompts = new();

    private static LibraryFolderInfo Folder(string token, string path, string name = "") => new(token, path, name);

    private LibrarySettingsViewModel CreateSut() => new(_options, _access.Object, _prompts.Object, NullLogger<LibrarySettingsViewModel>.Instance);

    private async Task<LibrarySettingsViewModel> CreateLoadedAsync(params LibraryFolderInfo[] folders)
    {
        _options.LibraryTokens = [.. folders.Select(f => f.Token)];

        foreach (LibraryFolderInfo folder in folders)
            _access.Setup(a => a.ResolveAsync(folder.Token)).ReturnsAsync(folder);

        LibrarySettingsViewModel sut = CreateSut();
        await sut.LoadAsync();

        return sut;
    }

    private void SetupPick(LibraryFolderInfo? picked, string path)
    {
        _access.Setup(a => a.PickAsync(It.IsAny<Func<string, bool>>()))
            .ReturnsAsync((Func<string, bool> accept) => accept(path) ? picked : null);
    }

    [Fact(DisplayName = "adding_a_folder_already_in_library_is_refused")]
    public async Task AddFolder_SamePathOtherCaseAndSeparator_IsRefused()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique\Rock"));
        SetupPick(Folder("t2", @"d:\musique\rock\"), @"d:\musique\rock\");

        // Act
        await sut.AddFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.Single(sut.Folders);
        Assert.True(sut.ShowDuplicateFolderWarning);
        Assert.Equal(["t1"], _options.LibraryTokens);
    }

    [Fact(DisplayName = "two_folders_with_same_display_name_are_not_duplicates")]
    public async Task AddFolder_SameNameOtherPath_IsAccepted()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\A\MP3", "MP3"));
        LibraryFolderInfo picked = Folder("t2", @"E:\B\MP3", "MP3");
        SetupPick(picked, picked.Path);

        // Act
        await sut.AddFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(2, sut.Folders.Count);
        Assert.False(sut.ShowDuplicateFolderWarning);
    }

    [Fact(DisplayName = "duplicate_folder_does_not_create_an_access_token")]
    public async Task AddFolder_Duplicate_ReturnsNoTokenAndLeavesTokensUntouched()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique"));
        bool? accepted = null;
        _access.Setup(a => a.PickAsync(It.IsAny<Func<string, bool>>()))
            .ReturnsAsync((Func<string, bool> accept) =>
            {
                accepted = accept(@"D:\Musique");

                return accepted.Value ? Folder("t-new", @"D:\Musique") : null;
            });

        // Act
        await sut.AddFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.False(accepted);
        Assert.Equal(["t1"], _options.LibraryTokens);
        Assert.Single(sut.Folders);
    }

    [Fact(DisplayName = "adding_a_new_folder_adds_token_and_row")]
    public async Task AddFolder_NewPath_AddsTokenAndRowAndClosesWarning()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique"));
        sut.ShowDuplicateFolderWarning = true;
        LibraryFolderInfo picked = Folder("t2", @"E:\Rips");
        SetupPick(picked, picked.Path);

        // Act
        await sut.AddFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.Equal(["t1", "t2"], _options.LibraryTokens);
        Assert.Equal(@"E:\Rips", sut.Folders[1].Path);
        Assert.False(sut.ShowDuplicateFolderWarning);
    }

    [Fact(DisplayName = "remove_disabled_when_one_folder_left")]
    public async Task CanRemoveFolders_OneFolder_IsFalse()
    {
        // Arrange
        // Act
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique"));

        // Assert
        Assert.False(sut.CanRemoveFolders);
    }

    [Fact(DisplayName = "remove_enabled_with_two_folders")]
    public async Task CanRemoveFolders_AfterAdd_IsTrueWithNotification()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique"));
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        LibraryFolderInfo picked = Folder("t2", @"E:\Rips");
        SetupPick(picked, picked.Path);

        // Act
        await sut.AddFolderCommand.ExecuteAsync(null);

        // Assert
        Assert.True(sut.CanRemoveFolders);
        Assert.Contains(nameof(LibrarySettingsViewModel.CanRemoveFolders), changed);
    }

    [Fact(DisplayName = "remove_keeps_last_visible_folder_with_dead_token")]
    public async Task Load_DeadToken_CountsOnlyDisplayedFolders()
    {
        // Arrange
        _options.LibraryTokens = ["t1", "dead"];
        _access.Setup(a => a.ResolveAsync("t1")).ReturnsAsync(Folder("t1", @"D:\Musique"));
        _access.Setup(a => a.ResolveAsync("dead")).ReturnsAsync((LibraryFolderInfo?)null);
        LibrarySettingsViewModel sut = CreateSut();

        // Act
        await sut.LoadAsync();
        await sut.RemoveFolderCommand.ExecuteAsync(sut.Folders[0]);

        // Assert
        Assert.Single(sut.Folders);
        Assert.False(sut.CanRemoveFolders);
        _prompts.Verify(p => p.ConfirmRemoveFolderAsync(It.IsAny<string>()), Times.Never);
        _access.Verify(a => a.Revoke(It.IsAny<string>()), Times.Never);
    }

    [Fact(DisplayName = "remove_folder_cancelled_changes_nothing")]
    public async Task RemoveFolder_Cancelled_ChangesNothing()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique"), Folder("t2", @"E:\Rips"));
        _prompts.Setup(p => p.ConfirmRemoveFolderAsync(It.IsAny<string>())).ReturnsAsync(false);

        // Act
        await sut.RemoveFolderCommand.ExecuteAsync(sut.Folders[1]);

        // Assert
        Assert.Equal(2, sut.Folders.Count);
        Assert.Equal(["t1", "t2"], _options.LibraryTokens);
        _access.Verify(a => a.Revoke(It.IsAny<string>()), Times.Never);
    }

    [Fact(DisplayName = "remove_folder_confirmed_removes_row_token_and_revokes")]
    public async Task RemoveFolder_Confirmed_RemovesRowTokenAndRevokes()
    {
        // Arrange
        LibrarySettingsViewModel sut = await CreateLoadedAsync(Folder("t1", @"D:\Musique"), Folder("t2", @"E:\Rips"));
        _prompts.Setup(p => p.ConfirmRemoveFolderAsync(@"E:\Rips")).ReturnsAsync(true);

        // Act
        await sut.RemoveFolderCommand.ExecuteAsync(sut.Folders[1]);

        // Assert
        Assert.Single(sut.Folders);
        Assert.Equal(["t1"], _options.LibraryTokens);
        Assert.False(sut.CanRemoveFolders);
        _access.Verify(a => a.Revoke("t2"), Times.Once);
    }

    [Theory(DisplayName = "new_badge_days_cannot_go_below_one")]
    [InlineData(0)]
    [InlineData(-5)]
    public void RecentDays_BelowOne_BecomesOne(double value)
    {
        // Arrange
        _options.AlbumRecentThresholdDays = 30;
        _options.ArtistRecentThresholdDays = 30;
        LibrarySettingsViewModel sut = CreateSut();

        // Act
        sut.AlbumRecentDays = value;
        sut.ArtistRecentDays = value;

        // Assert
        Assert.Equal(1, _options.AlbumRecentThresholdDays);
        Assert.Equal(1, _options.ArtistRecentThresholdDays);
    }

    [Fact(DisplayName = "new_badge_days_nan_keeps_current_value")]
    public void RecentDays_NaN_KeepsCurrentValue()
    {
        // Arrange
        _options.AlbumRecentThresholdDays = 30;
        _options.ArtistRecentThresholdDays = 14;
        LibrarySettingsViewModel sut = CreateSut();

        // Act
        sut.AlbumRecentDays = double.NaN;
        sut.ArtistRecentDays = double.NaN;

        // Assert
        Assert.Equal(30, _options.AlbumRecentThresholdDays);
        Assert.Equal(14, _options.ArtistRecentThresholdDays);
    }

    [Fact(DisplayName = "new_badge_days_nan_raises_property_changed_so_the_field_shows_the_kept_value")]
    public void RecentDays_NaN_RaisesPropertyChanged()
    {
        // Arrange
        _options.AlbumRecentThresholdDays = 30;
        _options.ArtistRecentThresholdDays = 14;
        LibrarySettingsViewModel sut = CreateSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        sut.AlbumRecentDays = double.NaN;
        sut.ArtistRecentDays = double.NaN;

        // Assert
        Assert.Contains(nameof(LibrarySettingsViewModel.AlbumRecentDays), changed);
        Assert.Contains(nameof(LibrarySettingsViewModel.ArtistRecentDays), changed);
        Assert.Equal(30, sut.AlbumRecentDays);
        Assert.Equal(14, sut.ArtistRecentDays);
    }

    [Fact(DisplayName = "write_tags_warning_visible_only_when_enabled")]
    public void WriteTagsWarning_FollowsTheOptionBothWays()
    {
        // Arrange
        _options.WriteTagsEnabled = false;
        LibrarySettingsViewModel sut = CreateSut();
        List<string?> changed = [];
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // Act
        bool before = sut.ShowWriteTagsWarning;
        sut.WriteTagsEnabled = true;
        bool whenOn = sut.ShowWriteTagsWarning;
        sut.WriteTagsEnabled = false;

        // Assert
        Assert.False(before);
        Assert.True(whenOn);
        Assert.False(sut.ShowWriteTagsWarning);
        Assert.Contains(nameof(LibrarySettingsViewModel.ShowWriteTagsWarning), changed);
    }
}