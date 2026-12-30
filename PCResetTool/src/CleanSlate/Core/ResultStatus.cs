using CleanSlate.Actions;

namespace CleanSlate.Core;

public enum ResultStatus
{
    Ok,
    Fail,
    Skip,
}

public static class ResultStatusHelper
{
    public static ResultStatus GetStatus(ResetActionResult result)
    {
        if (!result.Success) return ResultStatus.Fail;
        if (result.Summary.StartsWith("Skipped", StringComparison.OrdinalIgnoreCase)) return ResultStatus.Skip;
        return ResultStatus.Ok;
    }

    public static string Tag(ResultStatus status) => status switch
    {
        ResultStatus.Ok => "[OK]",
        ResultStatus.Skip => "[SKIP]",
        _ => "[FAIL]",
    };

    public static string Name(ResultStatus status) => status switch
    {
        ResultStatus.Ok => "OK",
        ResultStatus.Skip => "SKIP",
        _ => "FAIL",
    };
}
