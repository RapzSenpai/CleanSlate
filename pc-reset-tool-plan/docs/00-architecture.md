# Architecture & Project Structure

## Solution layout

```
PCResetTool/
├── PCResetTool.sln
├── app.manifest                      # requireAdministrator
├── src/
│   └── PCResetTool/
│       ├── PCResetTool.csproj
│       ├── Program.cs                # entry point
│       ├── AppContextInfo.cs         # app-wide constants (version, name)
│       │
│       ├── Actions/                  # Phase 2
│       │   ├── IResetAction.cs
│       │   ├── ResetActionResult.cs
│       │   ├── MachineGuidResetAction.cs
│       │   ├── HostnameResetAction.cs
│       │   ├── MacAddressResetAction.cs
│       │   ├── DnsArpCacheResetAction.cs
│       │   ├── BrowserDataCleanupAction.cs
│       │   ├── TempFilesCleanupAction.cs
│       │   └── RecentFilesCleanupAction.cs
│       │
│       ├── Core/
│       │   ├── ResetActionRegistry.cs   # discovers/holds all IResetAction instances
│       │   ├── ResetRunner.cs           # executes selected actions, dry-run or live
│       │   ├── ElevationHelper.cs       # verifies admin rights at startup
│       │   └── RestartRequirementTracker.cs
│       │
│       ├── App.xaml                  # Phase 3/4 — WPF entry, merges resource dictionaries
│       ├── App.xaml.cs
│       ├── MainWindow.xaml
│       ├── MainWindow.xaml.cs
│       ├── Resources/
│       │   ├── Colors.Light.xaml     # light theme color tokens
│       │   ├── Colors.Dark.xaml      # dark theme color tokens
│       │   └── Typography.xaml
│       ├── Controls/
│       │   ├── ActionChecklistItem.xaml
│       │   └── LogPanel.xaml
│       │
│       └── Logging/
│           └── RunLogger.cs          # Phase 5
│
└── tests/
    └── PCResetTool.Tests/            # Phase 6
        ├── PCResetTool.Tests.csproj
        └── ActionTests/
```

## Core design pattern: `IResetAction`

Every reset operation (MachineGuid, hostname, MAC, DNS, browser data, temp files,
recent files) implements the same interface. This is the backbone of the whole app
— the UI, the runner, and the logger all operate only against this interface, never
against a specific action's internals.

```csharp
public interface IResetAction
{
    string Id { get; }              // stable key, e.g. "machine-guid"
    string DisplayName { get; }     // shown in checklist, e.g. "Registry: MachineGuid"
    string Description { get; }     // one-line tooltip/help text
    bool RequiresRestart { get; }    // does this need reboot/service restart to apply?
    bool RequiresAdmin { get; }      // should always be true in this app, but explicit

    ResetActionResult DryRun();     // reports what WOULD change, changes nothing
    ResetActionResult Execute();    // performs the change, returns what changed
}

public record ResetActionResult(
    bool Success,
    string Summary,                 // one-line human-readable outcome
    IReadOnlyList<string> Details,  // line-by-line log entries
    bool RestartRequiredToApply
);
```

### Why this pattern

- The UI checklist just binds to `IEnumerable<IResetAction>` — adding a new action
  later means writing one new class and registering it; zero UI changes required.
- `DryRun()` and `Execute()` being symmetric means the "Dry Run" button in the UI is
  trivial: same selected actions, different method called.
- `ResetActionResult` gives the log panel structured data instead of parsing strings,
  so the log panel can color-code success/failure/warning lines.

## Execution flow

1. `Program.cs` starts, `ElevationHelper` checks for admin token. If not elevated,
   the manifest should have already forced a UAC prompt — if somehow not elevated,
   show an error and exit (do not silently attempt a partial run).
2. `MainWindow` loads, `ResetActionRegistry` builds the list of all `IResetAction`
   instances, checklist renders one row per action (see Phase 3/4).
3. User ticks desired actions, optionally clicks **Dry Run** first.
4. **Dry Run** → `ResetRunner.RunDryRun(selectedActions)` → calls `.DryRun()` on each,
   streams `ResetActionResult`s into the log panel, nothing on disk/registry changes.
5. **Go** → confirmation dialog (see Phase 5) → `ResetRunner.RunLive(selectedActions)`
   → calls `.Execute()` on each, streams results into log panel in real time.
6. After run: if any result had `RestartRequiredToApply == true`, show a clear banner/
   summary telling the user what still needs a reboot or adapter restart.

## Threading note

Reset actions touch registry/filesystem/WMI and must not block the UI thread.
Run `ResetRunner` work on a background `Task`, marshal log updates back to the UI
via `IProgress<ResetActionResult>` or `Dispatcher.Invoke`. Phase 3/4 covers this in
UI wiring detail.
