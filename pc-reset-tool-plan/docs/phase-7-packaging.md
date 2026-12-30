# Phase 7 — Packaging & Final Delivery

## Objective

Produce the final standalone `.exe` deliverable.

## Requirements

1. Publish command (adjust paths as needed):

   ```bash
   dotnet publish src/PCResetTool/PCResetTool.csproj -c Release -r win-x64 \
     --self-contained true \
     -p:PublishSingleFile=true \
     -p:PublishTrimmed=true \
     -p:IncludeNativeLibrariesForSelfExtract=true \
     -p:EnableCompressionInSingleFile=true \
     -o ./dist
   ```

2. Confirm the manifest (Phase 1) is embedded correctly in the published exe —
   double-click should still trigger the UAC prompt.
3. Rename/confirm output is `PCResetTool.exe` (single file, no companion `.dll`/
   `.json` files left alongside it in `./dist` — if any appear, revisit the
   `PublishSingleFile`/`SelfContained` settings).
4. Verify file size is reasonable for a WPF + .NET 8 self-contained app
   (typically tens of MB due to the bundled runtime — this is normal and expected
   for self-contained publishing; "lightweight" here means fast-starting and
   dependency-free at runtime, not a tiny file size).
5. Run the Phase 6.4 packaging smoke test against this exact output before
   considering the project done.

## Final deliverable checklist

- [ ] `PCResetTool.exe` — single file, self-contained, runs standalone.
- [ ] Launches with UAC prompt, no missing-runtime errors on a clean VM.
- [ ] Both themes present and switchable.
- [ ] All actions from Phase 2 present in the checklist and functioning per the
      Phase 6 verification table.
- [ ] Run logs written to `%LocalAppData%\PCResetTool\logs\`.

## Notes for distribution

- No installer is required or in scope — the deliverable is the bare exe, run
  manually by the user as stated in the original requirements.
- Since this exe isn't code-signed, Windows SmartScreen may show an "unknown
  publisher" warning on first run — this is expected for an unsigned personal
  utility and is not a bug to fix unless code-signing is explicitly added as a
  future phase (out of scope for this plan).
