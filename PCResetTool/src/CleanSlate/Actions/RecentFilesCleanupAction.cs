using Microsoft.Win32;
using CleanSlate.Core;

namespace CleanSlate.Actions;

public sealed class RecentFilesCleanupAction : IResetAction
{
    private const string RunMruKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU";
    private const string TypedPathsKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths";

    public string Id => "recent-files";

    public string DisplayName => "Recent files + Explorer history";

    public string Description =>
        "Clears the Recent items / Jump Lists folder and the Run dialog (RunMRU) and Explorer typed-path (TypedPaths) history.";

    public bool RequiresRestart => false;

    public bool RequiresAdmin => true;

    private static string RecentFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Recent");

    public ResetActionResult DryRun()
    {
        try
        {
            var details = new List<string>();
            string recent = RecentFolder;

            if (Directory.Exists(recent))
            {
                var (files, bytes) = FileCleanupHelper.MeasureDirectory(recent);
                details.Add($"Would clear: {recent} ({files} files, {FileCleanupHelper.FormatBytes(bytes)})");
            }
            else
            {
                details.Add($"Recent folder not found: {recent}");
            }

            int runCount = CountRegistryValues(RunMruKey);
            int typedCount = CountRegistryValues(TypedPathsKey);
            details.Add($@"Would clear {runCount} RunMRU value(s) under HKCU\{RunMruKey}.");
            details.Add($@"Would clear {typedCount} TypedPaths value(s) under HKCU\{TypedPathsKey}.");

            return new ResetActionResult(true, "Recent files and Explorer history would be cleared", details, false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "Recent files preview failed", new[] { ex.Message }, false);
        }
    }

    public ResetActionResult Execute()
    {
        try
        {
            var stats = new CleanupStats();
            var details = new List<string>();
            string recent = RecentFolder;

            if (Directory.Exists(recent))
            {
                FileCleanupHelper.DeleteDirectoryContents(recent, stats);
                details.Add($"Cleared Recent folder: {recent} ({stats.FilesDeleted} files deleted).");
            }
            else
            {
                details.Add($"Recent folder not found: {recent}");
            }

            foreach (var problem in stats.Problems.Take(15))
            {
                details.Add($"Skipped: {problem}");
            }

            if (stats.Problems.Count > 15)
            {
                details.Add($"... and {stats.Problems.Count - 15} more skipped item(s).");
            }

            var runMru = ClearRegistryValues(RunMruKey, details);
            var typedPaths = ClearRegistryValues(TypedPathsKey, details);
            bool success = runMru.Success && typedPaths.Success;
            int registryCleared = runMru.Cleared + typedPaths.Cleared;

            string summary = success
                ? $"Recent files cleared ({stats.FilesDeleted} files; {registryCleared} Explorer history values)"
                : "Recent files cleared, but some Explorer history could not be removed";

            return new ResetActionResult(success, summary, details, false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "Recent files cleanup failed", new[] { ex.Message }, false);
        }
    }

    private static int CountRegistryValues(string subKeyPath)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(subKeyPath, writable: false);
            return key?.ValueCount ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static (int Cleared, bool Success) ClearRegistryValues(string subKeyPath, List<string> details)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(subKeyPath, writable: true);
            if (key is null)
            {
                details.Add($@"Registry key not present (nothing to clear): HKCU\{subKeyPath}");
                return (0, true);
            }

            int cleared = 0;
            foreach (var name in key.GetValueNames())
            {
                key.DeleteValue(name, throwOnMissingValue: false);
                cleared++;
            }

            details.Add($@"Cleared {cleared} value(s) under HKCU\{subKeyPath}.");
            return (cleared, true);
        }
        catch (Exception ex)
        {
            details.Add($@"Failed to clear HKCU\{subKeyPath}: {ex.Message}");
            return (0, false);
        }
    }
}
