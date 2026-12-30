# Phase 2 — Reset Actions (Core Logic)

## Objective

Implement every `IResetAction` and the supporting `Core/` classes. This is the heart
of the tool — get this right and the UI (Phase 3) is just a thin shell over it.

## Requirements

### 2.1 — Shared interfaces (`Actions/IResetAction.cs`, `Actions/ResetActionResult.cs`)

Implement exactly as specified in `00-architecture.md`. All actions below implement
this interface.

### 2.2 — `MachineGuidResetAction`

- Target: `HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid`
- `DryRun()`: read current value, report "current → (new GUID would be generated)"
- `Execute()`: generate a new `Guid.NewGuid()`, write it to that key (requires admin,
  already covered by manifest), report old → new value in `Details`.
- `RequiresRestart`: true (some processes cache this at session start).
- Note for implementer: writing this key affects anything that binds identity/licensing
  to it. This is expected and intended per the project's explicit scope — just make
  sure the log output makes the old value visible in case the user wants to note it
  down before changing.

### 2.3 — `HostnameResetAction`

- Use `SetComputerNameEx` via P/Invoke (`kernel32.dll`) targeting
  `ComputerNamePhysicalDnsHostname` — cleaner and more reliable than shelling out to
  `Rename-Computer` or `wmic`.
- Generate a new name: short, plausible, e.g. `DESKTOP-` + random alphanumeric
  suffix matching Windows' own default naming convention.
- `DryRun()`: show current name → proposed new name, no write.
- `Execute()`: call the Win32 API, verify return value, report success/failure.
- `RequiresRestart`: true — full propagation needs reboot.

### 2.4 — `MacAddressResetAction`

- Enumerate adapters via `System.Net.NetworkInformation.NetworkInterface
  .GetAllNetworkInterfaces()`, skip loopback/virtual adapters, surface physical
  adapters (Ethernet/Wi-Fi) to the user.
- For each selected adapter: set registry value `NetworkAddress` under
  `HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\<NNNN>`
  (the class key for Net adapters), where `<NNNN>` is the adapter's instance subkey —
  match by matching `NetCfgInstanceId` or `DriverDesc` against the adapter found via
  `NetworkInterface`, don't assume subkey `0000` is always correct — **iterate
  subkeys and match, never hardcode an index.**
- Generate a new MAC respecting the locally-administered bit (set bit 1 of the first
  octet) so it doesn't collide with a real vendor OUI.
- After registry write, disable + re-enable the adapter (via WMI
  `Win32_NetworkAdapter.Disable()` / `.Enable()`, or `netsh interface set interface
  ... disable/enable`) so the new MAC takes effect without a full reboot.
- `DryRun()`: list adapters + current MACs + what the new MAC would be, no write.
- `RequiresRestart`: false if the disable/enable cycle is implemented and works;
  otherwise true as a fallback — implementer should test both and pick accordingly.

### 2.5 — `DnsArpCacheResetAction`

- Flush DNS resolver cache (equivalent of `ipconfig /flushdns` — can shell out to
  `ipconfig.exe` or use `DnsFlushResolverCache` via P/Invoke on `dnsapi.dll`).
- Clear ARP cache (equivalent of `netsh interface ip delete arpcache`, can shell out).
- Optionally release/renew DHCP lease (`ipconfig /release` + `/renew`) — gate this
  behind its own checkbox state or a sub-option, since it briefly drops connectivity.
- `RequiresRestart`: false.

### 2.6 — `BrowserDataCleanupAction`

- Scope: close relevant browser process first if running (optional — at minimum,
  warn in the UI confirmation step that open browsers should be closed first for a
  clean wipe), then clear:
  - Chrome/Edge: `%LocalAppData%\Google\Chrome\User Data\Default\{History, Cookies,
    Cache}` and Edge's equivalent path — delete the relevant files/folders, don't
    try to touch a live locked file if browser is open; handle `IOException` for
    locked files gracefully and report "skipped (in use)" rather than crashing.
  - Firefox: iterate profile folders under `%AppData%\Mozilla\Firefox\Profiles\`,
    clear `places.sqlite`, `cookies.sqlite`, `cache2/`.
- `DryRun()`: report what folders/files would be deleted and approximate size.
- `RequiresRestart`: false.

### 2.7 — `TempFilesCleanupAction`

- Clear `%TEMP%`, `%LocalAppData%\Temp`, and empty the Recycle Bin
  (`SHEmptyRecycleBin` via P/Invoke on `shell32.dll`, or `System.IO` + a documented
  Recycle Bin API — don't just delete files permanently if a safe API exists).
- Skip locked files gracefully, same pattern as 2.6.

### 2.8 — `RecentFilesCleanupAction`

- Clear `%AppData%\Microsoft\Windows\Recent` (Jump Lists / recent files list).
- Clear Explorer's typed-paths / run-history registry keys under
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU` and
  `TypedPaths`.

### 2.9 — `Core/ResetActionRegistry.cs`

- Returns an ordered `IReadOnlyList<IResetAction>` — this order is what the UI
  checklist displays, and also the execution order in `ResetRunner`. Suggested order:
  registry/identity items first (MachineGuid, Hostname), then network (MAC, DNS/ARP),
  then cleanup (browser, temp, recent) — identity changes first means if something
  fails partway, cleanup still ran.

### 2.10 — `Core/ResetRunner.cs`

- `RunDryRun(IEnumerable<IResetAction>)` and `RunLive(IEnumerable<IResetAction>)`,
  both `async`, both reporting progress via `IProgress<ResetActionResult>` so the UI
  can stream results as each action completes rather than waiting for all of them.
- Must continue running remaining actions if one fails (don't let one exception
  abort the whole batch) — collect failures, surface them all at the end.

### 2.11 — `Core/ElevationHelper.cs`

- `IsElevated()`: check via `WindowsIdentity.GetCurrent()` +
  `WindowsPrincipal.IsInRole(WindowsBuiltInRole.Administrator)`.

### 2.12 — `Core/RestartRequirementTracker.cs`

- Simple accumulator: after a run, collect which actions reported
  `RestartRequiredToApply == true`, used to build the end-of-run summary banner.

## Testing procedures (this phase)

- Unit test each action's `DryRun()` against a **mocked/faked** registry or
  filesystem layer where possible (wrap `Registry.LocalMachine` access behind a
  thin interface so tests don't need to touch the real system registry). See
  `phase-6-testing.md` for the full strategy — at minimum, stub this out now so
  Phase 6 isn't retrofitting testability.
- Manually verify (on a disposable VM, not the primary machine) that `Execute()`
  on each action does what it claims, one at a time, before wiring into the UI.

## Important considerations

- **Test on a VM or secondary machine first**, not the user's daily-driver PC,
  until every action's `Execute()` path has been manually verified at least once.
- All file/registry deletions should be wrapped in try/catch with per-item
  granularity — one locked file or missing key must not abort the whole action.
- Keep every destructive operation's actual implementation behind the
  `IResetAction` interface so Phase 3 never needs to know these details.
