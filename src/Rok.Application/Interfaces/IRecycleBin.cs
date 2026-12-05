namespace Rok.Application.Interfaces;

/// <summary>
/// Sends files and folders to the Windows Recycle Bin. Never deletes permanently.
/// </summary>
public interface IRecycleBin
{
    /// <summary>
    /// Tells whether the path lives on a volume that has a Recycle Bin (local fixed drive).
    /// </summary>
    /// <param name="path">Absolute path of a file or a folder.</param>
    /// <returns><c>true</c> if the path can be sent to the Recycle Bin without permanent deletion.</returns>
    bool CanRecycle(string path);

    /// <summary>
    /// Sends a file or a folder (with its content) to the Recycle Bin.
    /// </summary>
    /// <param name="path">Absolute path of a file or a folder.</param>
    /// <param name="cancellationToken">Token checked before the shell operation starts.</param>
    /// <returns>The outcome of the operation.</returns>
    Task<RecycleResult> SendToRecycleBinAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>
/// Outcome of a Recycle Bin operation.
/// </summary>
/// <param name="Succeeded">The shell reported success and no abort.</param>
/// <param name="ErrorCode">Shell error code, 0 when none.</param>
/// <param name="Aborted">The shell reported that the operation was aborted.</param>
public readonly record struct RecycleResult(bool Succeeded, int ErrorCode, bool Aborted);