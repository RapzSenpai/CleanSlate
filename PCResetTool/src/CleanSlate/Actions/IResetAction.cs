namespace CleanSlate.Actions;

public interface IResetAction
{
    string Id { get; }
    string DisplayName { get; }
    string Description { get; }
    bool RequiresRestart { get; }
    bool RequiresAdmin { get; }

    ResetActionResult DryRun();
    ResetActionResult Execute();
}
