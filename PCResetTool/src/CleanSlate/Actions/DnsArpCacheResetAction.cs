using System.Runtime.InteropServices;
using CleanSlate.Core;

namespace CleanSlate.Actions;

public sealed class DnsArpCacheResetAction : IResetAction
{
    [DllImport("dnsapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DnsFlushResolverCache();

    public string Id => "dns-arp-cache";

    public string DisplayName => "DNS + ARP caches";

    public string Description =>
        "Flushes the DNS resolver cache and clears the ARP cache. Does not release or renew the DHCP lease.";

    public bool RequiresRestart => false;

    public bool RequiresAdmin => true;

    public ResetActionResult DryRun()
    {
        return new ResetActionResult(
            true,
            "DNS and ARP caches would be cleared",
            new[]
            {
                "DNS resolver cache would be flushed (DnsFlushResolverCache, falling back to ipconfig /flushdns).",
                "ARP cache would be cleared (netsh interface ip delete arpcache).",
            },
            false);
    }

    public ResetActionResult Execute()
    {
        var details = new List<string>();
        bool dnsOk = FlushDns(details);
        bool arpOk = ClearArp(details);
        bool success = dnsOk && arpOk;

        return new ResetActionResult(
            success,
            success ? "DNS and ARP caches cleared" : "DNS/ARP cache reset failed or partially failed",
            details,
            false);
    }

    private static bool FlushDns(List<string> details)
    {
        try
        {
            if (DnsFlushResolverCache())
            {
                details.Add("DNS resolver cache flushed.");
                return true;
            }

            int error = Marshal.GetLastWin32Error();
            details.Add($"DnsFlushResolverCache returned false (error {error}); falling back to ipconfig /flushdns.");
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            details.Add($"DnsFlushResolverCache unavailable ({ex.Message}); falling back to ipconfig /flushdns.");
        }

        try
        {
            var result = ProcessRunner.Run("ipconfig.exe", "/flushdns");
            if (result.ExitCode == 0)
            {
                details.Add("DNS resolver cache flushed via ipconfig /flushdns.");
                return true;
            }

            details.Add($"ipconfig /flushdns failed (exit {result.ExitCode}): {FirstNonEmpty(result.StandardOutput, result.StandardError)}");
            return false;
        }
        catch (Exception ex)
        {
            details.Add($"ipconfig /flushdns failed: {ex.Message}");
            return false;
        }
    }

    private static bool ClearArp(List<string> details)
    {
        try
        {
            var result = ProcessRunner.Run("netsh.exe", "interface", "ip", "delete", "arpcache");
            if (result.ExitCode == 0)
            {
                details.Add("ARP cache cleared.");
                return true;
            }

            details.Add($"netsh arpcache delete failed (exit {result.ExitCode}): {FirstNonEmpty(result.StandardOutput, result.StandardError)}");
            return false;
        }
        catch (Exception ex)
        {
            details.Add($"netsh arpcache delete failed: {ex.Message}");
            return false;
        }
    }

    private static string FirstNonEmpty(string first, string second) =>
        !string.IsNullOrWhiteSpace(first) ? first : !string.IsNullOrWhiteSpace(second) ? second : "(no output)";
}
