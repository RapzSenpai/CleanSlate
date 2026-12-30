using CleanSlate.Actions;
using CleanSlate.Core;
using Wpf.Ui.Controls;

namespace CleanSlate.Controls;

public partial class SummaryDialog : FluentWindow
{
    public SummaryDialog(
        IReadOnlyList<IResetAction> actions,
        IReadOnlyList<ResetActionResult> results,
        IReadOnlyList<string> restartActions,
        string? logFilePath,
        string? logError)
    {
        InitializeComponent();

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

        HeadingText.Text = failed == 0 ? "Run complete" : "Run complete with failures";
        PopulateBody(actions, results, restartActions, logFilePath, logError, ok, failed, skipped);

        Loaded += (_, _) => CloseButton.Focus();
    }

    private void PopulateBody(
        IReadOnlyList<IResetAction> actions,
        IReadOnlyList<ResetActionResult> results,
        IReadOnlyList<string> restartActions,
        string? logFilePath,
        string? logError,
        int ok,
        int failed,
        int skipped)
    {
        Body.AppendLine($"Succeeded: {ok}   Failed: {failed}   Skipped: {skipped}", LogTone.Normal, bold: true);
        Body.AppendSpacer();

        for (int i = 0; i < actions.Count; i++)
        {
            var action = actions[i];

            if (i >= results.Count)
            {
                Body.AppendTag("FAIL", LogTone.Danger, $"{action.DisplayName} — not run (run aborted)");
                continue;
            }

            var result = results[i];
            ResultStatus status = ResultStatusHelper.GetStatus(result);
            (string tag, LogTone tone) = status switch
            {
                ResultStatus.Ok => ("OK", LogTone.Success),
                ResultStatus.Skip => ("SKIP", LogTone.Warning),
                _ => ("FAIL", LogTone.Danger),
            };

            Body.AppendTag(tag, tone, $"{action.DisplayName} — {result.Summary}");
        }

        Body.AppendSpacer();

        if (restartActions.Count > 0)
        {
            Body.AppendLine("Restart required to apply:", LogTone.Warning, bold: true);
            foreach (var name in restartActions)
            {
                Body.AppendLine("• " + name, LogTone.Warning);
            }

            Body.AppendLine("Restart when convenient; nothing was rebooted automatically.", LogTone.Muted);
        }
        else
        {
            Body.AppendLine("Restart required to apply: none", LogTone.Muted);
        }

        Body.AppendSpacer();

        if (!string.IsNullOrWhiteSpace(logFilePath))
        {
            Body.AppendLine($"Log file: {logFilePath}", LogTone.Info);
        }
        else
        {
            Body.AppendLine(
                $"Log file: not written{(string.IsNullOrWhiteSpace(logError) ? "." : $" ({logError})")}",
                LogTone.Danger);
        }
    }
}
