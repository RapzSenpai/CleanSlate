using System.Runtime.InteropServices;
using CleanSlate.Core;

namespace CleanSlate.Actions;

public sealed class TempFilesCleanupAction : IResetAction
{
    private const uint SherbNoConfirmation = 0x00000001;
    private const uint SherbNoProgressUi = 0x00000002;
    private const uint SherbNoSound = 0x00000004;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    public string Id => "temp-files";

    public string DisplayName => "Temp files + Recycle Bin";

    public string Description =>
        "Deletes the contents of the user's temp folders (locked files are skipped) and empties the Recycle Bin.";

    public bool RequiresRestart => false;

    public bool RequiresAdmin => true;

    public ResetActionResult DryRun()
    {
        try
        {
            var directories = GetTempDirectories();
            var details = new List<string>();
            int totalFiles = 0;
            long totalBytes = 0;

            foreach (var directory in directories)
            {
                var (files, bytes) = FileCleanupHelper.MeasureDirectory(directory);
                totalFiles += files;
                totalBytes += bytes;
                details.Add($"Would clear: {directory} ({files} files, {FileCleanupHelper.FormatBytes(bytes)})");
            }

            details.Add("Would empty the Recycle Bin.");
            details.Add("Locked or in-use files are skipped.");

            return new ResetActionResult(
                true,
                $"Temp cleanup preview: {totalFiles} files, {FileCleanupHelper.FormatBytes(totalBytes)} would be removed, plus the Recycle Bin",
                details,
                false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "Temp cleanup preview failed", new[] { ex.Message }, false);
        }
    }

    public ResetActionResult Execute()
    {
        try
        {
            var directories = GetTempDirectories();
            var stats = new CleanupStats();
            var details = new List<string>();

            foreach (var directory in directories)
            {
                int before = stats.FilesDeleted;
                FileCleanupHelper.DeleteDirectoryContents(directory, stats);
                details.Add($"Cleared: {directory} ({stats.FilesDeleted - before} files deleted)");
            }

            foreach (var problem in stats.Problems.Take(15))
            {
                details.Add($"Skipped: {problem}");
            }

            if (stats.Problems.Count > 15)
            {
                details.Add($"... and {stats.Problems.Count - 15} more skipped item(s).");
            }

            bool recycleBinOk = EmptyRecycleBin(details);
            string skippedNote = stats.Skipped > 0 ? $", {stats.Skipped} skipped" : string.Empty;

            string summary = recycleBinOk
                ? $"Temp files cleared ({stats.FilesDeleted} files, {FileCleanupHelper.FormatBytes(stats.BytesFreed)}{skippedNote}); Recycle Bin emptied"
                : $"Temp files cleared ({stats.FilesDeleted} files, {FileCleanupHelper.FormatBytes(stats.BytesFreed)}{skippedNote}), but emptying the Recycle Bin failed";

            return new ResetActionResult(recycleBinOk, summary, details, false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "Temp cleanup failed", new[] { ex.Message }, false);
        }
    }

    private static List<string> GetTempDirectories()
    {
        var directories = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return;
            }

            if (!Directory.Exists(fullPath)) return;
            if (seen.Add(fullPath)) directories.Add(fullPath);
        }

        Add(Path.GetTempPath());
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp"));
        return directories;
    }

    private static bool EmptyRecycleBin(List<string> details)
    {
        try
        {
            int hr = SHEmptyRecycleBin(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound);
            if (hr >= 0)
            {
                details.Add("Recycle Bin emptied.");
                return true;
            }

            details.Add($"SHEmptyRecycleBin failed (HRESULT 0x{hr:X8}).");
            return false;
        }
        catch (Exception ex)
        {
            details.Add($"SHEmptyRecycleBin failed: {ex.Message}");
            return false;
        }
    }
}
