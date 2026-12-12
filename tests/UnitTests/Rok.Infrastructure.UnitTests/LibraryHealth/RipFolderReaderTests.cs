using Moq;
using Rok.Application.Features.LibraryHealth.Replace;
using Rok.Application.Tag;
using Rok.Infrastructure.LibraryHealth;

namespace Rok.Infrastructure.UnitTests.LibraryHealth;

public sealed class RipFolderReaderTests : IDisposable
{
    private readonly DirectoryInfo _ripFolder = Directory.CreateTempSubdirectory("RipFolderReaderTests_");
    private readonly RipFolderReader _reader = new(new Mock<ITagService>().Object);

    public void Dispose() => _ripFolder.Delete(recursive: true);

    [Fact(DisplayName = "read_flags_the_capture_in_progress_when_the_ripper_marker_is_in_the_folder")]
    public async Task ReadAsync_FlagsTheCaptureInProgress_WhenTheRipperMarkerIsInTheFolder()
    {
        CreateFile(_ripFolder.FullName, RipFolderMarker.CaptureInProgressMarker);

        RipFolderContent content = await _reader.ReadAsync(_ripFolder.FullName);

        Assert.True(content.CaptureInProgress);
        Assert.Empty(content.Rips);
        Assert.Empty(content.Unreadable);
    }

    [Fact(DisplayName = "read_does_not_flag_the_capture_without_the_ripper_marker")]
    public async Task ReadAsync_DoesNotFlagTheCapture_WithoutTheRipperMarker()
    {
        CreateFile(_ripFolder.FullName, "cover.jpg");

        RipFolderContent content = await _reader.ReadAsync(_ripFolder.FullName);

        Assert.False(content.CaptureInProgress);
    }

    [Fact(DisplayName = "read_finds_the_ripper_marker_whatever_its_case")]
    public async Task ReadAsync_FindsTheRipperMarker_WhateverItsCase()
    {
        CreateFile(_ripFolder.FullName, RipFolderMarker.CaptureInProgressMarker.ToUpperInvariant());

        RipFolderContent content = await _reader.ReadAsync(_ripFolder.FullName);

        Assert.True(content.CaptureInProgress);
    }

    [Fact(DisplayName = "read_ignores_the_ripper_marker_in_a_sub_folder")]
    public async Task ReadAsync_IgnoresTheRipperMarker_InASubFolder()
    {
        string subFolder = Directory.CreateDirectory(Path.Combine(_ripFolder.FullName, "CD1")).FullName;
        CreateFile(subFolder, RipFolderMarker.CaptureInProgressMarker);

        RipFolderContent content = await _reader.ReadAsync(_ripFolder.FullName);

        Assert.False(content.CaptureInProgress);
    }

    private static void CreateFile(string folder, string name)
    {
        File.WriteAllBytes(Path.Combine(folder, name), []);
    }
}