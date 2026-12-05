using Rok.Infrastructure.FileSystem;

namespace Rok.Infrastructure.UnitTests.Files;

public class ShellRecycleBinTests
{
    [Fact(DisplayName = "recycle_flags_allow_undo_and_warn_before_permanent_delete")]
    public void RecycleFlags_AllowUndoAndWantNukeWarning()
    {
        const ushort allowUndo = 0x0040;
        const ushort wantNukeWarning = 0x4000;

        var flags = ShellRecycleBin.RecycleFlags;

        Assert.Equal(allowUndo, flags & allowUndo);
        Assert.Equal(wantNukeWarning, flags & wantNukeWarning);
    }

    [Fact(DisplayName = "pfrom_is_double_null_terminated")]
    public void BuildFrom_EndsWithTwoNulCharacters()
    {
        var from = ShellRecycleBin.BuildFrom(@"C:\Music\Album");

        Assert.Equal(@"C:\Music\Album" + "\0\0", from);
    }

    [Theory(DisplayName = "network_removable_and_unc_paths_are_not_recyclable")]
    [InlineData(DriveType.Network, false)]
    [InlineData(DriveType.Removable, false)]
    [InlineData(DriveType.CDRom, false)]
    [InlineData(DriveType.Unknown, false)]
    [InlineData(DriveType.NoRootDirectory, false)]
    [InlineData(DriveType.Ram, false)]
    [InlineData(DriveType.Fixed, true)]
    public void IsRecyclableVolume_OnlyFixedDrives(DriveType driveType, bool expected)
    {
        Assert.Equal(expected, ShellRecycleBin.IsRecyclableVolume(driveType));
    }

    [Theory(DisplayName = "unc_relative_and_empty_paths_cannot_be_recycled")]
    [InlineData(@"\\server\share\Album")]
    [InlineData(@"\\?\UNC\server\share\Album")]
    [InlineData(@"Music\Album")]
    [InlineData(@"C:foo.mp3")]
    [InlineData(@"\\?\C:\Music\Album")]
    [InlineData(@"C:/Music/Album")]
    [InlineData(@"C:\Music\..\Other")]
    [InlineData("")]
    public void CanRecycle_RejectsUncRelativeAndEmptyPaths(string path)
    {
        var sut = new ShellRecycleBin();

        Assert.False(sut.CanRecycle(path));
    }

    [Fact(DisplayName = "unc_path_is_refused_without_touching_the_shell")]
    public async Task SendToRecycleBinAsync_UncPath_ReturnsFailure()
    {
        var sut = new ShellRecycleBin();

        var result = await sut.SendToRecycleBinAsync(@"\\server\share\Album");

        Assert.False(result.Succeeded);
    }
}