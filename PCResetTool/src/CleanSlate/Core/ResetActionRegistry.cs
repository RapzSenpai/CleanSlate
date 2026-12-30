using CleanSlate.Actions;

namespace CleanSlate.Core;

public static class ResetActionRegistry
{
    public static IReadOnlyList<IResetAction> GetActions() => new IResetAction[]
    {
        new MachineGuidResetAction(),
        new HostnameResetAction(),
        new MacAddressResetAction(),
        new DnsArpCacheResetAction(),
        new BrowserDataCleanupAction(),
        new TempFilesCleanupAction(),
        new RecentFilesCleanupAction(),
    };
}
