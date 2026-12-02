using Microsoft.Extensions.Logging;
using Rok.Application.Tag;
using Rok.Shared;

namespace Rok.Import.Services;

public class FileSystemService(ILogger<FileSystemService> logger)
{
    private const int MinParallelDegree = 1;
    private const int MaxParallelDegree = 8;

    /// <summary>
    /// Lists the sub folders of a library root, the most recently created first.
    /// A sub folder the enumeration cannot look into is still listed (its parent could be read), so reading its files fails loudly.
    /// </summary>
    public List<string> GetFoldersByCreationDate(string path)
    {
        using PerfLogger perf = new(logger);

        return HandleDirectoryOperation(() =>
        {
            EnumerationOptions enumerationOptions = new()
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true
            };

            int maxDegree = Math.Clamp(Environment.ProcessorCount / 2, MinParallelDegree, MaxParallelDegree);

            return Directory.EnumerateDirectories(path, "*", enumerationOptions)
                        .AsParallel()
                        .WithDegreeOfParallelism(maxDegree)
                        .Where(di => !di.Contains("@Artist", StringComparison.OrdinalIgnoreCase))
                        .Select(dirPath => new DirectoryInfo(dirPath))
                        .OrderByDescending(di => di.CreationTime)
                        .Select(c => c.FullName)
                        .ToList();
        }, [], path);
    }

    /// <summary>
    /// Reads the music files of a folder, without its sub folders.
    /// </summary>
    /// <param name="path">The folder.</param>
    /// <param name="fillBasicProperties">Reads the basic properties of a file.</param>
    /// <param name="unreadFiles">Receives the files that exist but whose properties could not be read, so the caller can keep their track.</param>
    public List<TrackFile> GetMusicFiles(string path, Action<string, TrackFile> fillBasicProperties, ICollection<string>? unreadFiles = null)
    {
        List<TrackFile> files = [];

        try
        {
            foreach (string file in Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly))
            {
                if (!IsValidMusicFile(file))
                    continue;

                try
                {
                    TrackFile trackFile = new();
                    fillBasicProperties(file, trackFile);
                    files.Add(trackFile);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "An exception occurred while reading file properties '{File}'", file);

                    if (File.Exists(file))
                        unreadFiles?.Add(file);
                }
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogError(ex, "Access denied to folder '{Path}'", path);
            throw;
        }
        catch (IOException ex)
        {
            logger.LogError(ex, "I/O exception while accessing folder: '{Path}'", path);
            throw;
        }

        return files;
    }

    private static bool IsValidMusicFile(string filePath)
    {
        if (!AudioFormats.IsSupported(filePath))
            return false;

        if (FileHelpers.IsOnline(filePath))
            return false;

        return true;
    }

    private T HandleDirectoryOperation<T>(Func<T> operation, T defaultValue, string path)
    {
        try
        {
            return operation();
        }
        catch (AggregateException aggEx)
        {
            foreach (Exception ex in aggEx.InnerExceptions)
            {
                logger.LogError(aggEx, "An error occurred while accessing folders in {Path}: {ExceptionMessage}", path, ex.Message);
            }

            if (aggEx.InnerExceptions.Any(ex => ex is IOException or UnauthorizedAccessException))
                throw;
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogError(ex, "Access denied to the library folder {Path}: {ExceptionMessage}", path, ex.Message);
            throw;
        }
        catch (IOException ex)
        {
            logger.LogError(ex, "I/O exception while accessing folder: {Path}: {ExceptionMessage}", path, ex.Message);
            throw;
        }

        return defaultValue;
    }
}