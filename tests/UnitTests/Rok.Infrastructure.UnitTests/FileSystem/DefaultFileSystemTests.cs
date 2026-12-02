using Rok.Infrastructure.FileSystem;

namespace Rok.Infrastructure.UnitTests.FileSystem;

public class DefaultFileSystemTests
{
    [Fact(DisplayName = "write_all_text_replaces_the_file_and_leaves_no_temp_file")]
    public async Task WriteAllText_ReplacesTheFileAndLeavesNoTempFile()
    {
        // Arrange
        string folder = Path.Combine(Path.GetTempPath(), $"rok-fs-{Guid.NewGuid():N}");
        string path = Path.Combine(folder, "settings.json");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(path, "old content that is longer than the new one");
        DefaultFileSystem sut = new();

        try
        {
            // Act
            await sut.WriteAllTextAsync(path, "{}");

            // Assert
            Assert.Equal("{}", await File.ReadAllTextAsync(path));
            Assert.Equal([path], Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact(DisplayName = "write_all_text_failure_keeps_the_previous_file_intact")]
    public async Task WriteAllText_Failure_KeepsThePreviousFileIntact()
    {
        // Arrange
        string folder = Path.Combine(Path.GetTempPath(), $"rok-fs-{Guid.NewGuid():N}");
        string path = Path.Combine(folder, "settings.json");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(path, "previous");
        DefaultFileSystem sut = new();
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        try
        {
            // Act
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.WriteAllTextAsync(path, "new", cts.Token));

            // Assert
            Assert.Equal("previous", await File.ReadAllTextAsync(path));
            Assert.Equal([path], Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}