using System.IO;
using System.Text;
using CleanSlate.Actions;
using CleanSlate.Core;

namespace CleanSlate.Logging;

public sealed class RunLogger : IDisposable
{
    private const int DefaultKeepCount = 20;
    private readonly StreamWriter _writer;
    private readonly object _sync = new();

    private RunLogger(string filePath, StreamWriter writer)
    {
        FilePath = filePath;
        _writer = writer;
    }

    public string FilePath { get; }

    public static string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CleanSlate",
        "logs");

    public static RunLogger Create(bool dryRun)
    {
        Directory.CreateDirectory(LogDirectory);

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string path = Path.Combine(LogDirectory, $"run-{stamp}.log");
        int suffix = 2;

        while (File.Exists(path))
        {
            path = Path.Combine(LogDirectory, $"run-{stamp}-{suffix}.log");
            suffix++;
        }

        var writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = true,
        };

        var logger = new RunLogger(path, writer);
        logger.WriteLine($"{AppContextInfo.AppName} {AppContextInfo.Version}");
        logger.WriteLine($"Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        logger.WriteLine($"Mode: {(dryRun ? "Dry Run (no changes made)" : "Live Run")}");
        logger.WriteLine($"User: {Environment.UserName}  Machine: {Environment.MachineName}");
        logger.WriteLine(new string('-', 64));
        return logger;
    }

    public void WriteResult(ResetActionResult result)
    {
        ResultStatus status = ResultStatusHelper.GetStatus(result);

        lock (_sync)
        {
            _writer.WriteLine($"[{ResultStatusHelper.Name(status)}] {result.Summary}");

            foreach (var detail in result.Details)
            {
                _writer.WriteLine("    " + detail);
            }

            if (result.RestartRequiredToApply)
            {
                _writer.WriteLine("    Restart required to apply: yes");
            }

            _writer.WriteLine();
        }
    }

    public void WriteFooter(IReadOnlyList<ResetActionResult> results, IReadOnlyList<string> restartActions, bool dryRun)
    {
        int ok = 0;
        int failed = 0;
        int skipped = 0;

        foreach (var result in results)
        {
            switch (ResultStatusHelper.GetStatus(result))
            {
                case ResultStatus.Ok:
                    ok++;
                    break;
                case ResultStatus.Skip:
                    skipped++;
                    break;
                default:
                    failed++;
                    break;
            }
        }

        lock (_sync)
        {
            _writer.WriteLine(new string('-', 64));
            _writer.WriteLine($"Summary: {ok} succeeded, {failed} failed, {skipped} skipped (of {results.Count})");
            _writer.WriteLine($"Restart required to apply: {(restartActions.Count > 0 ? string.Join(", ", restartActions) : "none")}");

            if (dryRun)
            {
                _writer.WriteLine("Dry run: no changes were made.");
            }

            _writer.WriteLine($"Finished: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _writer.WriteLine($"Log file: {FilePath}");
        }
    }

    public void WriteLine(string text)
    {
        lock (_sync)
        {
            _writer.WriteLine(text);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _writer.Dispose();
        }
    }

    public static void PruneOldLogs(int keepCount = DefaultKeepCount)
    {
        try
        {
            if (!Directory.Exists(LogDirectory)) return;

            var files = new DirectoryInfo(LogDirectory)
                .GetFiles("run-*.log", SearchOption.TopDirectoryOnly)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var file in files.Skip(Math.Max(0, keepCount)))
            {
                try
                {
                    file.Delete();
                }
                catch
                {
                    // Best effort; one locked old log should not block pruning the rest.
                }
            }
        }
        catch
        {
            // Log pruning is best-effort and must never block startup.
        }
    }
}
