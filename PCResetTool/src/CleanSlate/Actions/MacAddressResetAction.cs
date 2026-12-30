using System.Net.NetworkInformation;
using System.Security.Cryptography;
using Microsoft.Win32;
using CleanSlate.Core;

namespace CleanSlate.Actions;

public sealed class MacAddressResetAction : IResetAction
{
    private const string NetworkClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
    private const string NetworkAddressValue = "NetworkAddress";

    private static readonly string[] VirtualKeywords =
    {
        "virtual", "hyper-v", "vmware", "virtualbox", "vbox", "tap-", "tap ",
        "tun", "vpn", "loopback", "bluetooth", "wan miniport", "pseudo",
        "npcap", "wireshark", "kernel debug", "wi-fi direct", "wifi direct",
        "teredo", "isatap", "6to4",
    };

    public string Id => "mac-address";

    public string DisplayName => "MAC address (physical adapters)";

    public string Description =>
        "Assigns a new locally administered MAC to each physical Ethernet/Wi-Fi adapter by setting the driver's " +
        "NetworkAddress override and restarting the adapter. Not all drivers honor this override.";

    public bool RequiresRestart => false;

    public bool RequiresAdmin => true;

    private sealed record AdapterInfo(
        NetworkInterface Adapter,
        string? RegistrySubKeyPath,
        string? CurrentOverride,
        byte[] CurrentMac);

    public ResetActionResult DryRun()
    {
        try
        {
            var adapters = FindAdapters();
            if (adapters.Count == 0)
            {
                return new ResetActionResult(
                    true,
                    "Skipped — no physical Ethernet or Wi-Fi adapters found",
                    new[] { "No eligible physical adapters were detected." },
                    false);
            }

            var details = new List<string>();
            int matched = 0;

            foreach (var adapter in adapters)
            {
                byte[] proposed = GenerateMac(adapter.CurrentMac);
                string current = FormatMac(adapter.CurrentMac);
                string next = FormatMac(proposed);
                string label = $"{adapter.Adapter.Description} ({adapter.Adapter.Name})";

                if (adapter.RegistrySubKeyPath is null)
                {
                    details.Add($"{label}: {current} -> {next} [no matching registry entry; would be skipped]");
                    continue;
                }

                matched++;
                details.Add($"{label}: {current} -> {next}");
                details.Add($"  Registry: HKLM\\{adapter.RegistrySubKeyPath} -> {NetworkAddressValue}");
                if (!string.IsNullOrEmpty(adapter.CurrentOverride))
                {
                    details.Add($"  Existing NetworkAddress override: {adapter.CurrentOverride}");
                }
            }

            if (matched == 0)
            {
                return new ResetActionResult(
                    true,
                    "Skipped — no matching network adapter registry entries found",
                    details,
                    false);
            }

            details.Add("Execute would write NetworkAddress and restart each matched adapter (disable/enable via netsh).");
            return new ResetActionResult(
                true,
                "MAC address would be reset on matched physical adapters",
                details,
                false);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(
                false,
                "MAC address preview failed",
                new[] { ex.Message },
                false);
        }
    }

    public ResetActionResult Execute()
    {
        var details = new List<string>();

        List<AdapterInfo> adapters;
        try
        {
            adapters = FindAdapters();
        }
        catch (Exception ex)
        {
            return new ResetActionResult(false, "MAC address reset failed", new[] { ex.Message }, false);
        }

        if (adapters.Count == 0)
        {
            return new ResetActionResult(
                true,
                "Skipped — no physical Ethernet or Wi-Fi adapters found",
                new[] { "No eligible physical adapters were detected." },
                false);
        }

        var matched = adapters.Where(a => a.RegistrySubKeyPath is not null).ToList();
        if (matched.Count == 0)
        {
            return new ResetActionResult(
                true,
                "Skipped — no matching network adapter registry entries found",
                adapters.Select(a => $"{a.Adapter.Description} ({a.Adapter.Name}): no matching registry entry.").ToList(),
                false);
        }

        int written = 0;
        int appliedLive = 0;
        int failed = 0;
        int restartNeeded = 0;

        foreach (var adapter in matched)
        {
            string label = $"{adapter.Adapter.Description} ({adapter.Adapter.Name})";
            string current = FormatMac(adapter.CurrentMac);
            byte[] proposedBytes = GenerateMac(adapter.CurrentMac);
            string proposedHex = Convert.ToHexString(proposedBytes);
            string proposedDisplay = FormatMac(proposedBytes);

            try
            {
                using var subKey = Registry.LocalMachine.OpenSubKey(adapter.RegistrySubKeyPath!, writable: true);
                if (subKey is null)
                {
                    failed++;
                    details.Add($"{label}: FAILED — registry key could not be opened for writing.");
                    continue;
                }

                string? oldOverride = subKey.GetValue(NetworkAddressValue) as string;
                subKey.SetValue(NetworkAddressValue, proposedHex, RegistryValueKind.String);
                string? readBack = subKey.GetValue(NetworkAddressValue) as string;

                if (!string.Equals(readBack, proposedHex, StringComparison.OrdinalIgnoreCase))
                {
                    failed++;
                    details.Add($"{label}: FAILED — NetworkAddress write could not be verified.");
                    continue;
                }

                written++;
                details.Add($"{label}: {current} -> {proposedDisplay}");
                details.Add($"  Old override: {(string.IsNullOrEmpty(oldOverride) ? "(none)" : oldOverride)}");

                bool cycled = TryRestartAdapter(adapter.Adapter.Name, details, label);
                if (!cycled)
                {
                    restartNeeded++;
                    details.Add($"{label}: adapter disable/enable did not complete — restart required to apply the new MAC.");
                    continue;
                }

                if (WaitForMac(adapter.Adapter.Id, proposedBytes, TimeSpan.FromSeconds(8)))
                {
                    appliedLive++;
                    details.Add($"{label}: adapter restarted and now reports {proposedDisplay}.");
                }
                else
                {
                    restartNeeded++;
                    details.Add($"{label}: NetworkAddress saved, but the adapter has not reported the new MAC yet — a restart may be required.");
                }
            }
            catch (Exception ex)
            {
                failed++;
                details.Add($"{label}: FAILED — {ex.Message}");
            }
        }

        foreach (var adapter in adapters.Where(a => a.RegistrySubKeyPath is null))
        {
            details.Add($"{adapter.Adapter.Description} ({adapter.Adapter.Name}): skipped — no matching registry entry.");
        }

        bool success = failed == 0;
        bool restartRequired = restartNeeded > 0;

        string summary;
        if (!success)
        {
            summary = $"MAC address reset failed on {failed} adapter(s)";
        }
        else if (restartRequired)
        {
            summary = "MAC address written; restart required for full effect";
        }
        else
        {
            summary = $"MAC address reset on {appliedLive} adapter(s)";
        }

        return new ResetActionResult(success, summary, details, restartRequired);
    }

    private static List<AdapterInfo> FindAdapters()
    {
        var result = new List<AdapterInfo>();

        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (!IsPhysicalCandidate(adapter)) continue;

            byte[] mac;
            try
            {
                mac = adapter.GetPhysicalAddress().GetAddressBytes();
            }
            catch
            {
                continue;
            }

            if (mac.Length != 6) continue;

            var (subKeyPath, currentOverride) = FindRegistryEntry(adapter);
            result.Add(new AdapterInfo(adapter, subKeyPath, currentOverride, mac));
        }

        return result;
    }

    private static bool IsPhysicalCandidate(NetworkInterface adapter)
    {
        if (adapter.NetworkInterfaceType is not (
            NetworkInterfaceType.Ethernet or
            NetworkInterfaceType.GigabitEthernet or
            NetworkInterfaceType.FastEthernetFx or
            NetworkInterfaceType.FastEthernetT or
            NetworkInterfaceType.Wireless80211))
        {
            return false;
        }

        string text = $"{adapter.Name} {adapter.Description}";
        foreach (var keyword in VirtualKeywords)
        {
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static (string? SubKeyPath, string? CurrentOverride) FindRegistryEntry(NetworkInterface adapter)
    {
        try
        {
            using var classKey = Registry.LocalMachine.OpenSubKey(NetworkClassKey, writable: false);
            if (classKey is null) return (null, null);

            var descriptionMatches = new List<(string Path, string? Override)>();

            foreach (var name in classKey.GetSubKeyNames())
            {
                if (name.Length != 4 || !name.All(char.IsDigit)) continue;

                using var subKey = classKey.OpenSubKey(name, writable: false);
                if (subKey is null) continue;

                string? instanceId = subKey.GetValue("NetCfgInstanceId") as string;
                string? networkAddress = subKey.GetValue(NetworkAddressValue) as string;

                if (!string.IsNullOrEmpty(instanceId) &&
                    instanceId.Equals(adapter.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return ($@"{NetworkClassKey}\{name}", networkAddress);
                }

                string? driverDesc = subKey.GetValue("DriverDesc") as string;
                if (!string.IsNullOrEmpty(driverDesc) &&
                    driverDesc.Equals(adapter.Description, StringComparison.OrdinalIgnoreCase))
                {
                    descriptionMatches.Add(($@"{NetworkClassKey}\{name}", networkAddress));
                }
            }

            // Fall back to DriverDesc only when the match is unambiguous.
            if (descriptionMatches.Count == 1)
            {
                return descriptionMatches[0];
            }

            return (null, null);
        }
        catch
        {
            return (null, null);
        }
    }

    private static byte[] GenerateMac(byte[] current)
    {
        for (int attempt = 0; attempt < 16; attempt++)
        {
            byte[] bytes = RandomNumberGenerator.GetBytes(6);
            bytes[0] = 0x02; // Locally administered, unicast.

            if (!bytes.AsSpan().SequenceEqual(current))
            {
                return bytes;
            }
        }

        byte[] fallback = (byte[])current.Clone();
        fallback[0] = 0x02;
        fallback[5] ^= 0xFF;
        return fallback;
    }

    private static bool TryRestartAdapter(string interfaceName, List<string> details, string label)
    {
        try
        {
            var disable = ProcessRunner.Run(
                "netsh.exe", "interface", "set", "interface", $"name={interfaceName}", "admin=disable");

            if (disable.ExitCode != 0)
            {
                details.Add($"{label}: netsh disable failed (exit {disable.ExitCode}): {FirstNonEmpty(disable.StandardOutput, disable.StandardError)}");
                return false;
            }

            Thread.Sleep(1500);

            var enable = ProcessRunner.Run(
                "netsh.exe", "interface", "set", "interface", $"name={interfaceName}", "admin=enable");

            if (enable.ExitCode != 0)
            {
                Thread.Sleep(1500);
                enable = ProcessRunner.Run(
                    "netsh.exe", "interface", "set", "interface", $"name={interfaceName}", "admin=enable");
            }

            if (enable.ExitCode != 0)
            {
                details.Add($"{label}: netsh enable failed (exit {enable.ExitCode}): {FirstNonEmpty(enable.StandardOutput, enable.StandardError)}");
                details.Add($"{label}: WARNING — the adapter may still be disabled; re-enable it manually if needed.");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            details.Add($"{label}: adapter restart failed: {ex.Message}");
            return false;
        }
    }

    private static bool WaitForMac(string adapterId, byte[] expected, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (!string.Equals(adapter.Id, adapterId, StringComparison.OrdinalIgnoreCase)) continue;

                    if (adapter.GetPhysicalAddress().GetAddressBytes().AsSpan().SequenceEqual(expected))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Adapter may be mid-restart; keep polling.
            }

            Thread.Sleep(500);
        }

        return false;
    }

    private static string FormatMac(byte[] bytes) =>
        string.Join(":", bytes.Select(b => b.ToString("X2")));

    private static string FirstNonEmpty(string first, string second) =>
        !string.IsNullOrWhiteSpace(first) ? first : !string.IsNullOrWhiteSpace(second) ? second : "(no output)";
}
