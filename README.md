<p align="center">
  <img src="cleanslate-icon-preview.png" alt="CleanSlate icon" width="96">
</p>

<h1 align="center">CleanSlate</h1>

Windows desktop utility that resets local machine identifiers and clears common traces on demand. Built in C# with WPF and WPF-UI (`4.0.3`), targeting `net10.0-windows`. Runs as a single self-contained executable with admin elevation via manifest.

This is a personal tool for your own Windows machine. It only touches user-mode Windows state (registry, adapter settings, and local files). It does not modify BIOS, firmware, or TPM identifiers.

## Included actions

`MachineGuid` reset, hostname reset, MAC address reset, DNS and ARP cache reset, browser data cleanup, temp files cleanup, and recent files cleanup.

Includes a Dry Run mode, a checklist, a log panel, and light/dark themes. Some changes need a restart or adapter toggle to apply, and the UI flags those after a run.

## Download

Grab the latest `CleanSlate.exe` from [Releases](https://github.com/RapzSenpai/CleanSlate/releases/latest). It is a single self-contained `win-x64` executable and requires no .NET runtime installed. Double-click to run; Windows will show a UAC prompt for administrator access.

## Build

Requires the .NET 10 SDK on Windows.

```powershell
dotnet build PCResetTool/CleanSlate.sln -c Release
```

To publish a single `win-x64` executable:

```powershell
dotnet publish PCResetTool/src/CleanSlate/CleanSlate.csproj -c Release -o PCResetTool/dist
```

## Layout

- `PCResetTool/src/CleanSlate/`: WPF app (`Actions/`, `Core/`, `Controls/`, `Logging/`, `Resources/`)
- `pc-reset-tool-plan/`: design notes and phase docs (start at `pc-reset-tool-plan/README.md`)
- `cleanslate.ico`: app icon
