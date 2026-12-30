using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CleanSlate.Actions;

public sealed class HostnameResetAction : IResetAction
{
    private const int ComputerNamePhysicalDnsHostname = 5;
    private const int ComputerNamePhysicalNetBIOS = 4;
    private const string Prefix = "DESKTOP-";
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private const int SuffixLength = 7;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetComputerNameEx(int nameType, string buffer);

    public string Id => "hostname";

    public string DisplayName => "Hostname";

    public string Description =>
        "Renames the PC to a new DESKTOP-XXXXXXX name using SetComputerNameEx. Takes effect after a restart.";

    public bool RequiresRestart => true;

    public bool RequiresAdmin => true;

    public ResetActionResult DryRun()
    {
        string current = Environment.MachineName;
        string proposed = GenerateName(current);

        return new ResetActionResult(
            true,
            "Hostname would be changed",
            new[]
            {
                $"Current: {current}",
                $"Proposed: {proposed}",
                "Restart required to apply.",
            },
            true);
    }

    public ResetActionResult Execute()
    {
        string current = Environment.MachineName;
        string newName = GenerateName(current);

        try
        {
            if (!SetComputerNameEx(ComputerNamePhysicalDnsHostname, newName))
            {
                int error = Marshal.GetLastWin32Error();
                return new ResetActionResult(
                    false,
                    "Hostname reset failed",
                    new[]
                    {
                        $"Current: {current}",
                        $"Proposed: {newName}",
                        $"SetComputerNameEx failed: {new Win32Exception(error).Message} (error {error}).",
                    },
                    false);
            }

            bool netBiosOk = SetComputerNameEx(ComputerNamePhysicalNetBIOS, newName);
            int netBiosError = netBiosOk ? 0 : Marshal.GetLastWin32Error();

            var details = new List<string>
            {
                $"Old: {current}",
                $"New: {newName}",
            };

            if (netBiosOk)
            {
                details.Add("Restart required to apply.");
            }
            else
            {
                details.Add($"Warning: NetBIOS name update failed: {new Win32Exception(netBiosError).Message} (error {netBiosError}).");
                details.Add("Restart required to apply.");
            }

            return new ResetActionResult(
                true,
                netBiosOk ? "Hostname reset (restart required)" : "Hostname reset with warning (restart required)",
                details,
                true);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(
                false,
                "Hostname reset failed",
                new[] { ex.Message },
                false);
        }
    }

    private static string GenerateName(string current)
    {
        Span<char> suffix = stackalloc char[SuffixLength];
        for (int attempt = 0; attempt < 10; attempt++)
        {
            for (int i = 0; i < suffix.Length; i++)
            {
                suffix[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            }

            string candidate = Prefix + new string(suffix);
            if (!candidate.Equals(current, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return Prefix + RandomNumberGenerator.GetInt32(1000000, 10000000);
    }
}
