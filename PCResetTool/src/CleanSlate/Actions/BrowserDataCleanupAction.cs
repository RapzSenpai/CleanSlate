using System.Diagnostics;
using CleanSlate.Core;

namespace CleanSlate.Actions;

public sealed class BrowserDataCleanupAction : IResetAction
{
    private sealed record CleanupTarget(string Path, bool IsDirectory, string Label);

    public string Id => "browser-data";

    public string DisplayName => "Browser data (Chrome, Edge, Firefox)";

    public string Description =>
        "Deletes history, cookies, and cache for Chrome, Edge, and Firefox profiles. " +
        "Close browsers first for a complete wipe; locked files are skipped.";

    public bool RequiresRestart => false;

    public bool RequiresAdmin => true;

    public ResetActionResult DryRun()
    {
        try
        {
            var targets = CollectTargets();
            var running = GetRunningBrowsers();

            if (targets.Count == 0)
            {
                return new ResetActionResult(
                    true,
                    "Skipped — no supported browser data found",
                    new[] { "No Chrome, Edge, or Firefox profile data was found for the current user." },
                    false);
            }

            var details = new List<string>();
            int totalFiles = 0;
            long totalBytes = 0;

            foreach (var target in targets)
            {
                if (target.IsDirectory)
                {
                    var (files, bytes) = FileCleanupHelper.MeasureDirectory(target.Path);
                    totalFiles += files;
                    totalBytes += bytes;
                    details.Add($"Would delete: {target.Path} ({target.Label}, {files} files, {FileCleanupHelper.FormatBytes(bytes)})");
                }
                else
                {
                    long bytes = FileCleanupHelper.GetFileLength(target.Path);
                    totalFiles++;
                    totalBytes += bytes;
                    details.Add($"Would delete: {target.Path} ({target.Label}, {FileCleanupHelper.FormatBytes(bytes)})");
                }
            }

            if (running.Count > 0)
            {
                details.Add($"Note: running browser process(es): {string.Join(", ", running)}. Close them for a complete cleanup.");
            }

            details.Add("Deletion is permanent (not moved to the Recycle Bin).");

            return new ResetActionResult(
                true,
                $"Browser cleanup preview: {totalFiles} files, {FileCleanupHelper.FormatBytes(totalBytes)} would be removed",
                details,
                false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "Browser cleanup preview failed", new[] { ex.Message }, false);
        }
    }

    public ResetActionResult Execute()
    {
        try
        {
            var targets = CollectTargets();
            var running = GetRunningBrowsers();

            if (targets.Count == 0)
            {
                return new ResetActionResult(
                    true,
                    "Skipped — no supported browser data found",
                    new[] { "No Chrome, Edge, or Firefox profile data was found for the current user." },
                    false);
            }

            var stats = new CleanupStats();
            var details = new List<string>();

            foreach (var target in targets)
            {
                if (target.IsDirectory)
                {
                    int before = stats.FilesDeleted;
                    FileCleanupHelper.DeleteDirectoryContents(target.Path, stats);
                    int deleted = stats.FilesDeleted - before;
                    if (deleted > 0)
                    {
                        details.Add($"Cleared cache: {target.Path} ({deleted} files)");
                    }
                }
                else
                {
                    long bytes = FileCleanupHelper.GetFileLength(target.Path);
                    if (FileCleanupHelper.TryDeleteFile(target.Path, stats))
                    {
                        details.Add($"Deleted: {target.Path} ({target.Label}, {FileCleanupHelper.FormatBytes(bytes)})");
                    }
                }
            }

            foreach (var problem in stats.Problems.Take(20))
            {
                details.Add($"Skipped: {problem}");
            }

            if (stats.Problems.Count > 20)
            {
                details.Add($"... and {stats.Problems.Count - 20} more skipped item(s).");
            }

            if (running.Count > 0)
            {
                details.Add($"Note: browser process(es) running during cleanup: {string.Join(", ", running)}.");
            }

            if (stats.FilesDeleted == 0 && stats.Skipped > 0)
            {
                return new ResetActionResult(
                    true,
                    "Skipped — browser files are in use (close browsers and retry)",
                    details,
                    false);
            }

            if (stats.FilesDeleted == 0)
            {
                return new ResetActionResult(true, "Browser data already clean (nothing to delete)", details, false);
            }

            string skippedNote = stats.Skipped > 0 ? $", {stats.Skipped} skipped (in use)" : string.Empty;
            return new ResetActionResult(
                true,
                $"Browser data cleared ({stats.FilesDeleted} files, {FileCleanupHelper.FormatBytes(stats.BytesFreed)}{skippedNote})",
                details,
                false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "Browser cleanup failed", new[] { ex.Message }, false);
        }
    }

    private static List<CleanupTarget> CollectTargets()
    {
        var targets = new List<CleanupTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        AddChromiumTargets(targets, seen, Path.Combine(localAppData, "Google", "Chrome", "User Data"), "Chrome");
        AddChromiumTargets(targets, seen, Path.Combine(localAppData, "Microsoft", "Edge", "User Data"), "Edge");

        AddFirefoxTargets(targets, seen, Path.Combine(roamingAppData, "Mozilla", "Firefox", "Profiles"));
        AddFirefoxTargets(targets, seen, Path.Combine(localAppData, "Mozilla", "Firefox", "Profiles"));

        return targets;
    }

    private static void AddChromiumTargets(List<CleanupTarget> targets, HashSet<string> seen, string userDataRoot, string browser)
    {
        if (!Directory.Exists(userDataRoot)) return;

        string[] profileDirs;
        try { profileDirs = Directory.GetDirectories(userDataRoot); }
        catch { return; }

        foreach (var profileDir in profileDirs)
        {
            string name = Path.GetFileName(profileDir);
            if (!name.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            AddFileTarget(targets, seen, Path.Combine(profileDir, "History"), $"{browser} {name} history");
            AddFileTarget(targets, seen, Path.Combine(profileDir, "Cookies"), $"{browser} {name} cookies");
            AddFileTarget(targets, seen, Path.Combine(profileDir, "Network", "Cookies"), $"{browser} {name} cookies");
            AddDirectoryTarget(targets, seen, Path.Combine(profileDir, "Cache"), $"{browser} {name} cache");
        }
    }

    private static void AddFirefoxTargets(List<CleanupTarget> targets, HashSet<string> seen, string profilesRoot)
    {
        if (!Directory.Exists(profilesRoot)) return;

        string[] profileDirs;
        try { profileDirs = Directory.GetDirectories(profilesRoot); }
        catch { return; }

        string[] dbFiles =
        {
            "places.sqlite", "places.sqlite-wal", "places.sqlite-shm",
            "cookies.sqlite", "cookies.sqlite-wal", "cookies.sqlite-shm",
        };

        foreach (var profileDir in profileDirs)
        {
            string name = Path.GetFileName(profileDir);

            foreach (var dbFile in dbFiles)
            {
                AddFileTarget(targets, seen, Path.Combine(profileDir, dbFile), $"Firefox {name} {dbFile}");
            }

            AddDirectoryTarget(targets, seen, Path.Combine(profileDir, "cache2"), $"Firefox {name} cache2");
        }
    }

    private static void AddFileTarget(List<CleanupTarget> targets, HashSet<string> seen, string path, string label)
    {
        try
        {
            if (!File.Exists(path)) return;
            string fullPath = Path.GetFullPath(path);
            if (seen.Add(fullPath))
            {
                targets.Add(new CleanupTarget(fullPath, false, label));
            }
        }
        catch
        {
            // Unreadable path; skip it.
        }
    }

    private static void AddDirectoryTarget(List<CleanupTarget> targets, HashSet<string> seen, string path, string label)
    {
        try
        {
            if (!Directory.Exists(path)) return;
            string fullPath = Path.GetFullPath(path);
            if (seen.Add(fullPath))
            {
                targets.Add(new CleanupTarget(fullPath, true, label));
            }
        }
        catch
        {
            // Unreadable path; skip it.
        }
    }

    private static List<string> GetRunningBrowsers()
    {
        var running = new List<string>();
        var candidates = new[] { ("chrome", "Chrome"), ("msedge", "Edge"), ("firefox", "Firefox") };

        foreach (var (processName, label) in candidates)
        {
            Process[] processes;
            try { processes = Process.GetProcessesByName(processName); }
            catch { continue; }

            try
            {
                if (processes.Length > 0)
                {
                    running.Add(label);
                }
            }
            finally
            {
                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }
        }

        return running;
    }
}
