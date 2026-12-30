# Phase 6 — Testing

## Objective

Validate the full app, end to end, on a disposable environment, before packaging
the final exe.

## Testing environment requirement (read first)

**Do all Execute-mode testing on a disposable Windows VM or secondary machine —
never on the primary daily-driver PC.** Several actions (hostname, MachineGuid,
MAC address) are exactly the kind of change you do not want to debug for the
first time on the machine you actually use. Dry Run mode is safe anywhere; Execute
mode is VM-only until the app is fully trusted.

## 6.1 — Unit tests (automatable, run anywhere)

- Each `IResetAction`'s `DryRun()` tested against a faked registry/filesystem layer
  (per the interface seam noted in Phase 2.1) — confirm it reports correctly and
  performs zero writes.
- `ResetActionRegistry` returns actions in the documented, stable order.
- `ResetRunner` continues executing remaining actions when one throws (use a stub
  `IResetAction` that always throws, confirm the batch still completes and reports
  the failure).
- `ThemeManager` theme-switch event fires and persists correctly (can test the
  persistence read/write in isolation from the UI).

## 6.2 — Manual integration tests (VM required for Execute-mode items)

For **each** action, verify both modes:

| Action | Dry Run check | Execute check (VM only) |
|---|---|---|
| MachineGuid | Shows current value, no write occurs (`Get-ItemProperty` before/after match) | Registry value changes to a new valid GUID |
| Hostname | Shows current → proposed name | `hostname` command shows new name after reboot |
| MAC Address | Lists adapters + current/proposed MACs | `ipconfig /all` shows new MAC after adapter re-enable or reboot |
| DNS/ARP cache | Reports cache would be cleared | `ipconfig /displaydns` and `arp -a` show cleared/reduced entries |
| Browser cleanup | Lists files/folders that would be removed | Files actually removed; browser opens with no history after |
| Temp files | Reports approx size to be freed | `%TEMP%` and Recycle Bin actually emptied |
| Recent files | Lists Jump List/MRU entries | Start Menu / Explorer recent lists actually cleared |

## 6.3 — UI/UX tests

- Resize window at multiple sizes, confirm layout holds.
- Toggle theme repeatedly, confirm no visual artifacts or leftover default-colored
  controls.
- Attempt to click Execute with nothing selected (should be disabled/no-op).
- Attempt rapid double-click on Execute (should not start two concurrent runs).
- Confirm the restart-required banner appears/disappears correctly based on which
  actions were actually run.

## 6.4 — Packaging smoke test (after Phase 7)

- Copy the published single-file exe to a clean VM with **no .NET runtime
  installed**, confirm it still launches (validates `SelfContained` actually
  worked).
- Confirm file size and startup time meet the "lightweight and fast" goal —
  flag if the exe is unexpectedly large (trimming misconfigured) or slow to start.

## Expected outcomes / exit criteria for this phase

- [ ] All unit tests pass.
- [ ] Every action verified in both Dry Run and Execute mode on a VM, matching
      the table above.
- [ ] No crash reproducible from any UI interaction tried during manual testing.
- [ ] Packaged exe runs standalone on a runtime-less clean VM.
