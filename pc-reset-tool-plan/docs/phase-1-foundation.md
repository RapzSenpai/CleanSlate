# Phase 1 — Foundation & Project Scaffolding

## Objective

Stand up the solution skeleton, project files, manifest, and the empty structure
described in `00-architecture.md`, with nothing functional yet beyond "it builds,
launches a blank elevated window, and exits cleanly."

## Requirements

1. Create `PCResetTool.sln` with one project: `src/PCResetTool/PCResetTool.csproj`.
   - Target framework: `net8.0-windows`
   - `<OutputType>WinExe</OutputType>`
   - `<UseWPF>true</UseWPF>` (see Phase 3/4 — the UI is WPF, not WinForms)
   - `<SelfContained>true</SelfContained>`, `<RuntimeIdentifier>win-x64</RuntimeIdentifier>`
   - `<PublishSingleFile>true</PublishSingleFile>`
   - `<PublishTrimmed>true</PublishTrimmed>` (verify this doesn't break WMI/reflection
     usage later in Phase 2 — if it does, disable trimming rather than fight it)
2. Add `app.manifest` with:
   ```xml
   <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
   ```
   and wire it into the `.csproj` via `<ApplicationManifest>app.manifest</ApplicationManifest>`.
3. Create `App.xaml` / `App.xaml.cs` with a minimal entry point: starts WPF and
   shows an empty `MainWindow` (just a plain window, no theme/content yet — that's
   Phase 3/4).
4. Create `AppContextInfo.cs`: static class holding `AppName`, `Version`, and any
   constant strings used across the app (keeps literals out of scattered files).
5. Create the folder structure exactly as laid out in `00-architecture.md`
   (`Actions/`, `Core/`, `Resources/`, `Controls/`, `Logging/`), even
   though most folders are empty until later phases — this avoids structural churn.
6. Create `tests/PCResetTool.Tests/PCResetTool.Tests.csproj` (xUnit or MSTest, pick
   one and use it consistently) referencing the main project, with a single trivial
   passing test to confirm the test project wires up correctly.

## Implementation guidelines

- Do not add any NuGet package in this phase. Everything needed for scaffolding is
  in the SDK/BCL.
- Keep `Program.cs` under 20 lines. All real logic belongs in later files, not here.
- Confirm the manifest actually triggers a UAC prompt on `dotnet run` — if it
  doesn't, the manifest isn't wired correctly; fix before moving on. This is a
  hard gate for Phase 2 (registry/adapter writes will fail silently otherwise).

## Verification / definition of done

- [ ] `dotnet build` succeeds with zero warnings related to project configuration.
- [ ] Running the built exe shows a UAC elevation prompt, then an empty window.
- [ ] `dotnet test` runs and passes the placeholder test.
- [ ] Folder structure matches `00-architecture.md` exactly.

## Common pitfalls

- Forgetting `uiAccess="false"` can cause the manifest to be rejected unless the
  exe is signed and placed in a secure location — always set it explicitly to false.
- `PublishTrimmed` + `System.Management` (WMI, used in Phase 2) can conflict —
  note this now, confirm in Phase 2, don't silently leave trimming broken.
