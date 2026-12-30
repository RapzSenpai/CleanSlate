using CleanSlate.Actions;

namespace CleanSlate.Core;

public sealed class RestartRequirementTracker
{
    private readonly List<string> _actionNames = new();

    public IReadOnlyList<string> ActionNames => _actionNames;

    public bool AnyRestartRequired => _actionNames.Count > 0;

    public void Record(IResetAction action, ResetActionResult result)
    {
        if (result.RestartRequiredToApply && !_actionNames.Contains(action.DisplayName))
        {
            _actionNames.Add(action.DisplayName);
        }
    }

    public void Clear() => _actionNames.Clear();
}
