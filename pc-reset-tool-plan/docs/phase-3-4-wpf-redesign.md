# Phase 3/4 (Revised) — WPF + WPF-UI Migration, Monochrome Design System

> This document **replaces** `phase-3-ui.md` and `phase-4-themes.md` from the
> original plan. The terminal-inspired aesthetic and the WinForms UI layer are
> both dropped. Everything from Phase 2 (`IResetAction`, `ResetActionRegistry`,
> `ResetRunner`, `ElevationHelper`) is unaffected — this is a presentation-layer
> swap only. Phase 5 (logging/safety) and Phase 6 (testing) concepts still apply,
> just against the new UI.

## Objective

Rebuild the UI on **WPF** using the **WPF-UI (lepoco)** library for native
Windows 11 Fluent chrome (rounded corners, proper theming, Mica background
support), with a custom **monochrome design system**: black-and-white structural
colors, and accent color reserved only for subtext/status meaning. No terminal
glyphs, no green/cyan/amber "hacker" palette as the primary look.

## Why this over the original plan

- WinForms controls can't be restyled convincingly — the native chrome reads as
  dated regardless of color changes.
- WPF-UI gives Fluent-style rounded, modern controls out of the box, with a
  real templating system (XAML) for anything it doesn't cover natively.
- Startup/runtime cost stays close to the original WinForms build — WPF is still
  a native, DirectX-backed UI framework, not a browser engine. No WebView2,
  no Chromium process, no IPC overhead.
- `IResetAction` / `ResetRunner` / `ElevationHelper` from Phase 2 don't change at
  all — only `MainForm.cs` and everything under the old `UI/` folder is replaced.

## 1. Project changes

- Change the UI project to a WPF application (`<UseWPF>true</UseWPF>` instead of
  `<UseWindowsForms>true</UseWindowsForms>` in the `.csproj`; keep
  `net8.0-windows`, `SelfContained`, `PublishSingleFile`, the app manifest, and
  elevation requirement exactly as in Phase 1 — none of that changes).
- Add the **WPF-UI** NuGet package (`dotnet add package WPF-UI`).
- Delete the old `UI/` folder contents (`MainForm.cs`, `MainForm.Designer.cs`,
  `UI/Theme/*`, `UI/Controls/*`) and rebuild as described below. Keep `Actions/`,
  `Core/`, and `Logging/` untouched.

## 2. New folder structure (replaces old `UI/`)

```
src/PCResetTool/
├── App.xaml                      # application entry, resource dictionaries merged here
├── App.xaml.cs
├── MainWindow.xaml                # replaces MainForm
├── MainWindow.xaml.cs
├── Resources/
│   ├── Colors.Light.xaml          # light theme color tokens
│   ├── Colors.Dark.xaml           # dark theme color tokens
│   └── Typography.xaml            # font family, sizes, weights
├── Controls/
│   ├── ActionChecklistItem.xaml   # one row: checkbox + name + status subtext
│   └── LogPanel.xaml              # scrolling result/output list
```

## 3. Color system (monochrome base + semantic subtext accents)

Define every color as a named token (a `SolidColorBrush` resource), never a
literal hex inline in a control. Two resource dictionaries — one per theme —
define the same token names with different values, so no XAML view ever branches
on "is this dark mode."

### Structural tokens (black/white based — these carry ~95% of the UI)

| Token | Dark value | Light value | Used for |
|---|---|---|---|
| `ColorBackground` | `#0A0A0A` (near-black, not pure `#000`) | `#FAFAFA` (near-white, not pure `#FFF`) | Window background |
| `ColorSurface` | `#161616` | `#FFFFFF` | Cards/panels, one step off background |
| `ColorSurfaceElevated` | `#1F1F1F` | `#F2F2F2` | Hover/pressed states, elevated cards |
| `ColorBorder` | `#2A2A2A` | `#E0E0E0` | 1px card/divider borders |
| `ColorForeground` | `#FFFFFF` (pure white text) | `#000000` (pure black text) | Primary text — this is the one place pure black/white IS used, per your spec |
| `ColorForegroundMuted` | `#A0A0A0` | `#5C5C5C` | Secondary/muted body text |

### Accent tokens (reserved for subtext/status meaning only — used sparingly)

| Token | Value (same in both themes, adjust saturation per theme if needed for contrast) | Semantic use |
|---|---|---|
| `ColorAccentSuccess` | green, e.g. `#3FD17A` | "completed successfully" subtext, success glyphs |
| `ColorAccentWarning` | amber, e.g. `#E3B341` | "requires restart" subtext, warnings |
| `ColorAccentDanger` | red, e.g. `#F85149` | failure subtext only |
| `ColorAccentInfo` | blue or cyan, e.g. `#539BF5` | informational subtext, selected-state subtext |

**Rule for implementer:** these four accent tokens may appear in: status subtext
under a checklist item (e.g. "Last run: cleared 1.2 GB" in muted gray, "Requires
restart" in amber), the log panel's per-line status label, and small status dots/
badges. They must **never** be used for large surface fills, button backgrounds,
or primary text — the structural black/white/gray tokens carry the UI's actual
visual weight. Accent color should always read as "a small detail calling out
meaning," never as "the theme."

### Example resource dictionary shape (`Colors.Dark.xaml`)

```xml
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                     xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Color x:Key="ColorBackgroundColor">#0A0A0A</Color>
    <SolidColorBrush x:Key="ColorBackground" Color="{StaticResource ColorBackgroundColor}"/>

    <Color x:Key="ColorForegroundColor">#FFFFFF</Color>
    <SolidColorBrush x:Key="ColorForeground" Color="{StaticResource ColorForegroundColor}"/>

    <!-- ...repeat for every token in the tables above... -->
</ResourceDictionary>
```

`Colors.Light.xaml` mirrors every key name with light-mode values. Theme
switching = swapping which dictionary is merged into `App.Resources` at runtime
(WPF-UI's `ApplicationThemeManager.Apply(...)` handles the OS-level Fluent parts;
your two color dictionaries handle your own custom tokens on top of it).

## 4. Typography

- Use **Segoe UI Variable** (ships with Windows 11; falls back to `Segoe UI` on
  Windows 10) for all UI text — this is the actual native Win11 system font,
  which reinforces the "this belongs on this OS" feeling you're after.
- Reserve a monospace font (`Cascadia Mono` / `Consolas`) **only** for the log
  panel's result lines, since raw run output genuinely reads better fixed-width.
  Everything else (labels, buttons, headers) uses Segoe UI Variable.
- Type scale: pick 3 sizes and stop — e.g. 20px (section headers), 14px (body/
  labels), 12px (muted subtext). Consistency here matters more than the exact
  numbers.

## 5. Layout / component plan

- **MainWindow**: WPF-UI `FluentWindow` as the root (gives you the native Win11
  rounded corners + optional Mica backdrop for free).
- **Checklist rows**: WPF-UI `CardControl` or a plain `Border` with
  `CornerRadius="8"` and `ColorBorder` stroke, containing a `CheckBox` + two
  `TextBlock`s (title in `ColorForeground`, subtext in `ColorForegroundMuted` or
  an accent token per the rule above).
- **Buttons**: WPF-UI `Button` with its `Appearance="Primary"` for Execute,
  default/secondary appearance for Dry Run — don't hand-roll button styling,
  the library's built-in appearances already match the "premium Win11" look.
- **Log panel**: a `ScrollViewer` containing an `ItemsControl` bound to an
  `ObservableCollection<ResetActionResult>` (same `ResetActionResult` type from
  Phase 2 — no change needed there), each item templated with status
  color + monospace detail text.
- **Theme toggle**: WPF-UI has a built-in light/dark/system toggle pattern via
  `ApplicationThemeManager` — use it rather than hand-building a toggle button.

## 6. What to explicitly avoid (per your direction)

- No MaterialDesignInXamlToolkit, no Material ripple/card style.
- No terminal glyphs (`[OK]`, `>_`, bracket-status-prefixes) as primary UI
  elements — status can still use a small colored dot/icon, but not literal
  terminal-text styling.
- No large blocks of accent color (no green/cyan/amber panel backgrounds) —
  accent is subtext/detail only, per the color rule above.
- No WebView2 / HTML-CSS approach — stay native WPF for the performance reasons
  discussed.

## 7. Verification / definition of done

- [ ] App builds and runs as a WPF app with WPF-UI's `FluentWindow` chrome
      visible (rounded corners, native-feeling title bar).
- [ ] Light and dark mode both show pure black or white **only** for primary
      text (`ColorForeground`), with every background/surface using the
      near-black/near-white tokens (not pure `#000`/`#FFF`).
- [ ] Accent colors appear only in subtext/status contexts, never as a large
      fill.
- [ ] Toggling theme at runtime updates every bound control with no restart.
- [ ] All existing `IResetAction` wiring (checklist → `ResetRunner` → log
      panel) still functions identically to the WinForms version functionally,
      just restyled.
