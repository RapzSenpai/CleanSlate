using System.Security;

namespace CleanSlate.Core;

internal sealed class CleanupStats
{
    public int FilesDeleted { get; set; }
    public int DirectoriesDeleted { get; set; }
    public int Skipped { get; set; }
    public long BytesFreed { get; set; }
    public List<string> Problems { get; } = new();
}

internal static class FileCleanupHelper
{
    public static (int Files, long Bytes) MeasureDirectory(string directory)
    {
        int files = 0;
        long bytes = 0;
        MeasureDirectoryCore(directory, ref files, ref bytes);
        return (files, bytes);
    }

    public static void DeleteDirectoryContents(string directory, CleanupStats stats)
    {
        if (!Directory.Exists(directory)) return;

        string[] filePaths;
        try { filePaths = Directory.GetFiles(directory); }
        catch (Exception ex) when (IsExpectedFileException(ex))
        {
            RecordSkipped(stats, directory, ex);
            return;
        }

        foreach (var file in filePaths)
        {
            TryDeleteFile(file, stats);
        }

        string[] subDirectories;
        try { subDirectories = Directory.GetDirectories(directory); }
        catch (Exception ex) when (IsExpectedFileException(ex))
        {
            RecordSkipped(stats, directory, ex);
            return;
        }

        foreach (var sub in subDirectories)
        {
            if (IsReparsePoint(sub))
            {
                stats.Skipped++;
                continue;
            }

            DeleteDirectoryContents(sub, stats);

            try
            {
                if (Directory.Exists(sub) && Directory.GetFileSystemEntries(sub).Length == 0)
                {
                    Directory.Delete(sub);
                    stats.DirectoriesDeleted++;
                }
            }
            catch (Exception ex) when (IsExpectedFileException(ex))
            {
                RecordSkipped(stats, sub, ex);
            }
        }
    }

    public static bool TryDeleteFile(string path, CleanupStats stats)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;

            long length = info.Length;
            info.Delete();
            stats.FilesDeleted++;
            stats.BytesFreed += length;
            return true;
        }
        catch (Exception ex) when (IsExpectedFileException(ex))
        {
            RecordSkipped(stats, path, ex);
            return false;
        }
    }

    public static long GetFileLength(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? info.Length : 0;
        }
        catch (Exception ex) when (IsExpectedFileException(ex))
        {
            return 0;
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.0} KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:0.0} MB";
        return $"{mb / 1024.0:0.00} GB";
    }

    private static void MeasureDirectoryCore(string directory, ref int files, ref long bytes)
    {
        string[] filePaths;
        try { filePaths = Directory.GetFiles(directory); }
        catch (Exception ex) when (IsExpectedFileException(ex)) { return; }

        foreach (var file in filePaths)
        {
            try
            {
                bytes += new FileInfo(file).Length;
                files++;
            }
            catch (Exception ex) when (IsExpectedFileException(ex)) { }
        }

        string[] subDirectories;
        try { subDirectories = Directory.GetDirectories(directory); }
        catch (Exception ex) when (IsExpectedFileException(ex)) { return; }

        foreach (var sub in subDirectories)
        {
            if (IsReparsePoint(sub)) continue;
            MeasureDirectoryCore(sub, ref files, ref bytes);
        }
    }

    private static bool IsReparsePoint(string directory)
    {
        try
        {
            return (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception ex) when (IsExpectedFileException(ex))
        {
            return true;
        }
    }

    private static void RecordSkipped(CleanupStats stats, string path, Exception ex)
    {
        stats.Skipped++;
        stats.Problems.Add($"{path} ({ex.Message})");
    }

    private static bool IsExpectedFileException(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException or NotSupportedException;
}
