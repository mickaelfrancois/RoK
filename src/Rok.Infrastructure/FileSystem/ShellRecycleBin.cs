using System.Runtime.InteropServices;
using Rok.Application.Interfaces;

namespace Rok.Infrastructure.FileSystem;

/// <summary>
/// Recycle Bin backed by the shell <c>SHFileOperationW</c> API, run on a dedicated STA thread.
/// </summary>
public sealed class ShellRecycleBin : IRecycleBin
{
    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;
    private const ushort FofWantNukeWarning = 0x4000;
    private const string LongPathPrefix = @"\\?\";

    internal const ushort RecycleFlags = FofAllowUndo | FofNoConfirmation | FofNoErrorUi | FofSilent | FofWantNukeWarning;

    internal static bool IsRecyclableVolume(DriveType driveType) => driveType == DriveType.Fixed;

    internal static string BuildFrom(string path) => path + "\0\0";

    /// <summary>The shell needs a full backslash path: drive-relative, forward-slash or dot-segment paths could be resolved elsewhere or deleted for good.</summary>
    private static bool IsFullyQualified(string path)
    {
        return Path.IsPathFullyQualified(path)
               && string.Equals(path.TrimEnd('\\'), Path.GetFullPath(path).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public bool CanRecycle(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        if (path.StartsWith(LongPathPrefix, StringComparison.Ordinal))
            return false;

        if (path.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathRooted(path))
            return false;

        try
        {
            if (!IsFullyQualified(path))
                return false;

            var root = Path.GetPathRoot(path);

            if (string.IsNullOrEmpty(root))
                return false;

            return IsRecyclableVolume(new DriveInfo(root).DriveType);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public Task<RecycleResult> SendToRecycleBinAsync(string path, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<RecycleResult>(cancellationToken);

        if (!CanRecycle(path))
            return Task.FromResult(new RecycleResult(false, 0, false));

        var completion = new TaskCompletionSource<RecycleResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(Delete(path));
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "RecycleBin"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return completion.Task;
    }

    private static RecycleResult Delete(string path)
    {
        var from = BuildFrom(path);
        int error;
        bool aborted;

        if (Environment.Is64BitProcess)
        {
            var op = new ShFileOpStruct64 { wFunc = FoDelete, pFrom = from, fFlags = RecycleFlags };
            error = SHFileOperation64(ref op);
            aborted = op.fAnyOperationsAborted;
        }
        else
        {
            var op = new ShFileOpStruct32 { wFunc = FoDelete, pFrom = from, fFlags = RecycleFlags };
            error = SHFileOperation32(ref op);
            aborted = op.fAnyOperationsAborted;
        }

        return new RecycleResult(error == 0 && !aborted, error, aborted);
    }

    // SHFILEOPSTRUCTW is declared under byte packing on 32-bit and natural packing on 64-bit (shellapi.h).
    [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct32
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;

        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;

        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct64
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;

        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;

        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation32(ref ShFileOpStruct32 lpFileOp);

    [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation64(ref ShFileOpStruct64 lpFileOp);
}