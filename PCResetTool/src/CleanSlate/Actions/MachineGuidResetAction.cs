using Microsoft.Win32;

namespace CleanSlate.Actions;

public sealed class MachineGuidResetAction : IResetAction
{
    private const string KeyPath = @"SOFTWARE\Microsoft\Cryptography";
    private const string ValueName = "MachineGuid";

    public string Id => "machine-guid";

    public string DisplayName => "Registry: MachineGuid";

    public string Description =>
        "Generates a new Windows MachineGuid under HKLM\\SOFTWARE\\Microsoft\\Cryptography. " +
        "Takes effect after a restart. Software licenses or identities bound to the old value may be affected.";

    public bool RequiresRestart => true;

    public bool RequiresAdmin => true;

    public ResetActionResult DryRun()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(KeyPath, writable: false);
            if (key is null)
            {
                return new ResetActionResult(
                    false,
                    "MachineGuid reset unavailable",
                    new[] { $@"HKLM\{KeyPath} was not found." },
                    false);
            }

            string? current = key.GetValue(ValueName) as string;
            if (string.IsNullOrWhiteSpace(current))
            {
                return new ResetActionResult(
                    true,
                    "MachineGuid would be created",
                    new[]
                    {
                        $@"HKLM\{KeyPath}\{ValueName}: (not set)",
                        "New value: a new GUID would be generated on Execute.",
                        "Restart required to fully apply.",
                    },
                    true);
            }

            return new ResetActionResult(
                true,
                "MachineGuid would be reset",
                new[]
                {
                    $"Current: {current}",
                    "New value: a new GUID would be generated on Execute.",
                    "Restart required to fully apply.",
                },
                true);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(
                false,
                "MachineGuid preview failed",
                new[] { ex.Message },
                false);
        }
    }

    public ResetActionResult Execute()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(KeyPath, writable: true);
            if (key is null)
            {
                return new ResetActionResult(
                    false,
                    "MachineGuid reset unavailable",
                    new[] { $@"HKLM\{KeyPath} could not be opened for writing." },
                    false);
            }

            string? oldValue = key.GetValue(ValueName) as string;
            string newValue = Guid.NewGuid().ToString();

            key.SetValue(ValueName, newValue, RegistryValueKind.String);

            string? readBack = key.GetValue(ValueName) as string;
            bool verified = string.Equals(readBack, newValue, StringComparison.OrdinalIgnoreCase);

            var details = new List<string>
            {
                $"Old: {(string.IsNullOrWhiteSpace(oldValue) ? "(not set)" : oldValue)}",
                $"New: {newValue}",
            };

            if (!verified)
            {
                details.Add("Read-back did not match the value that was written.");
            }
            else
            {
                details.Add("Restart required to fully apply.");
            }

            return new ResetActionResult(
                verified,
                verified ? "MachineGuid reset (restart required)" : "MachineGuid write could not be verified",
                details,
                verified);
        }
        catch (Exception ex)
        {
            return new ResetActionResult(
                false,
                "MachineGuid reset failed",
                new[] { ex.Message },
                false);
        }
    }
}
