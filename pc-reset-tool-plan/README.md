# PC Reset Tool — Development Plan

## Read order

1. `README.md` (this file) — project summary, goals, non-goals
2. `docs/00-architecture.md` — project structure, tech stack, design patterns
3. `docs/phase-1-foundation.md`
4. `docs/phase-2-reset-actions.md`
5. `docs/phase-3-4-wpf-redesign.md` — covers Phase 3 and Phase 4 (WPF UI + design system)
6. `docs/phase-5-logging-safety.md`
7. `docs/phase-6-testing.md`
8. `docs/phase-7-packaging.md`
9. `docs/appendix-reset-actions-reference.md` — technical reference for every registry key / API call used

Follow the phases **in order**. Each phase file is self-contained: it has objectives,
requirements, what "done" looks like, and how to verify it before moving to the next
phase. Do not skip ahead — later phases assume earlier phases' interfaces exist.

## Project summary

A lightweight Windows desktop utility, built in C# / .NET, that resets "traces" and
machine-level identifiers on the user's own PC. It is run manually, on demand, by the
PC's owner, to return the machine to a clean-feeling state (new hostname, new
MachineGuid, new adapter MAC, cleared browser/temp/DNS data, etc.).

**This is a personal utility for the owner's own, already-modified Windows
installation.** It is not intended to defeat licensing enforcement, anti-cheat
systems, or any other party's security controls, and it does not touch BIOS/UEFI,
firmware-level identifiers, or TPM-backed hardware IDs. Keep all implementation
within user-mode Windows (registry, WMI, OS-exposed adapter settings, file system).

## Goals

- Single, standalone, self-contained `.exe`. No installer, no external runtime
  dependency, fast startup.
- Monochrome UI on WPF (WPF-UI / Fluent chrome): black-and-white structural
  colors with light and dark themes, and accent color reserved only for subtext
  and status meaning.
- One main window, checklist of reset actions, a log/output panel, a Dry Run mode,
  and a Go/Execute button.
- Each reset action is isolated behind a common interface so actions can be added,
  removed, or toggled independently without UI rework.
- Admin-elevated by manifest (not runtime UAC prompts mid-execution).
- Some actions require a restart or adapter re-enable to fully apply — the tool
  must say so explicitly rather than imply an instant effect.

## Non-goals / explicit exclusions

- No BIOS/UEFI/firmware modification.
- No modification of anti-cheat-specific or DRM-specific hardware fingerprints.
- No public-IP / ISP-level network changes (only local adapter state: MAC, DNS
  cache, ARP cache, DHCP lease renewal).
- No persistence/background service — this is a manually-run, on-demand utility.
- No telemetry, no network calls out from the tool itself.

## Tech stack (locked in)

- **Language / runtime:** C# / .NET 8 (LTS)
- **UI framework:** WPF with the WPF-UI (lepoco) NuGet package for native
  Windows 11 Fluent chrome (rounded corners, Mica, built-in light/dark theming)
- **Packaging:** `dotnet publish`, self-contained, single-file, trimmed
- **No external NuGet dependencies** unless a phase explicitly calls for one —
  prefer BCL (`Microsoft.Win32`, `System.Management`, `System.Net.NetworkInformation`,
  `System.Diagnostics`) over third-party packages, to keep the exe lightweight and
  dependency-free.

## Final deliverable

A single file: `PCResetTool.exe`, self-contained, runnable by double-click (with a
UAC elevation prompt from the embedded manifest), with no other files required
alongside it.
