using CleanSlate.Actions;

namespace CleanSlate.Core;

public sealed class ResetRunner
{
    public Task<IReadOnlyList<ResetActionResult>> RunDryRun(
        IEnumerable<IResetAction> actions,
        IProgress<ResetActionResult>? progress = null)
        => RunAsync(actions, dryRun: true, progress);

    public Task<IReadOnlyList<ResetActionResult>> RunLive(
        IEnumerable<IResetAction> actions,
        IProgress<ResetActionResult>? progress = null)
        => RunAsync(actions, dryRun: false, progress);

    private static Task<IReadOnlyList<ResetActionResult>> RunAsync(
        IEnumerable<IResetAction> actions,
        bool dryRun,
        IProgress<ResetActionResult>? progress)
    {
        var selected = actions.ToList();

        return Task.Run<IReadOnlyList<ResetActionResult>>(() =>
        {
            var results = new List<ResetActionResult>(selected.Count);

            foreach (var action in selected)
            {
                ResetActionResult result;
                try
                {
                    result = dryRun ? action.DryRun() : action.Execute();
                }
                catch (Exception ex)
                {
                    result = new ResetActionResult(
                        false,
                        $"{action.DisplayName} failed: {ex.Message}",
                        new[] { $"{ex.GetType().Name}: {ex.Message}" },
                        false);
                }

                results.Add(result);
                progress?.Report(result);
            }

            return results;
        });
    }
}
