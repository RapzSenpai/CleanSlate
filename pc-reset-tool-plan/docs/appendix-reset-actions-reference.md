# Appendix — Reset Actions Technical Reference

Quick-reference for the exact registry keys / APIs referenced across Phase 2.
Keep this appendix updated if any implementation detail changes during
development — it should always match what the code actually does.

## Registry keys touched

| Purpose | Key | Value |
|---|---|---|
| Machine GUID | `HKLM\SOFTWARE\Microsoft\Cryptography` | `MachineGuid` (string) |
| Adapter MAC override | `HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\<NNNN>` | `NetworkAddress` (string, 12 hex chars, no separators) |
| Run/typed path history | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU` | multiple values |
| Typed paths | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths` | multiple values |
| Theme preference (app's own) | `HKCU\Software\PCResetTool` | `Theme` (string: "Dark"/"Light") |

## Win32 APIs used (P/Invoke)

| API | DLL | Purpose |
|---|---|---|
| `SetComputerNameEx` | `kernel32.dll` | Rename the PC (hostname) |
| `DnsFlushResolverCache` | `dnsapi.dll` | Flush DNS cache (alternative to shelling out) |
| `SHEmptyRecycleBin` | `shell32.dll` | Empty Recycle Bin safely |

## Shell commands used (when P/Invoke isn't simpler)

| Command | Purpose |
|---|---|
| `ipconfig /flushdns` | DNS cache flush (fallback if not using `dnsapi.dll` directly) |
| `netsh interface ip delete arpcache` | ARP cache clear |
| `ipconfig /release` / `ipconfig /renew` | DHCP lease cycle (optional sub-action) |
| `netsh interface set interface "<name>" disable` / `enable` | Adapter cycle to apply new MAC without reboot |

## File/folder paths touched

| Purpose | Path |
|---|---|
| Chrome data | `%LocalAppData%\Google\Chrome\User Data\Default\` (`History`, `Cookies`, `Cache\`) |
| Edge data | `%LocalAppData%\Microsoft\Edge\User Data\Default\` (same sub-items) |
| Firefox data | `%AppData%\Mozilla\Firefox\Profiles\<profile>\` (`places.sqlite`, `cookies.sqlite`, `cache2\`) |
| Temp files | `%TEMP%`, `%LocalAppData%\Temp` |
| Recent files / Jump Lists | `%AppData%\Microsoft\Windows\Recent\` |
| App's own logs | `%LocalAppData%\PCResetTool\logs\` |

## Explicitly out of scope (do not implement, do not ask again)

- BIOS/UEFI settings or firmware NVRAM.
- TPM-backed hardware identifiers.
- Anti-cheat-specific or DRM-specific hardware fingerprints/driver-level IDs.
- Public IP address / ISP-level changes (local adapter MAC and DHCP lease only).
- Any outbound network call from the tool itself (no telemetry, no update checker,
  no phone-home of any kind).
