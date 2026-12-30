namespace CleanSlate.Actions;

public record ResetActionResult(
    bool Success,
    string Summary,
    IReadOnlyList<string> Details,
    bool RestartRequiredToApply);
