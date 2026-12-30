# Phase 5 — Logging, Confirmation & Safety Rails

## Objective

Add the safety and record-keeping layer around the already-functional reset
actions and UI: a persistent run log file, a clear confirmation step before any
destructive run, and defensive checks that prevent obviously bad situations
(running with nothing selected, running twice concurrently, etc. — some of this
overlaps Phase 3 but is finalized here).

## Requirements

### 5.1 — `Logging/RunLogger.cs`

- Writes a timestamped plain-text log file per run to
  `%LocalAppData%\PCResetTool\logs\run-yyyyMMdd-HHmmss.log`.
- Log file content: every `ResetActionResult` (status, summary, details) plus a
  header (app version, timestamp, dry-run vs live) and a footer (overall
  success/failure count, restart-required list).
- This is independent of the on-screen `LogPanel` — the file log is the
  durable record; the panel is the live view. Both consume the same
  `ResetActionResult` stream, just two different sinks.
- Keep the last N log files (e.g. 20) and prune older ones on startup — don't let
  this grow unbounded.

### 5.2 — Pre-execute confirmation dialog

- Shown when "EXECUTE" is clicked, before `ResetRunner.RunLive` is invoked.
- Content should clearly state:
  - Number of actions selected and their names (short list, not full detail).
  - A reminder that some actions need a restart to fully apply.
  - A one-line reminder to close browsers first if browser cleanup is selected.
  - Two buttons: "Cancel" (default/focused) and "Yes, Execute" — never make the
    destructive option the default-focused button.
- This dialog itself should use the app's monochrome design tokens for visual
  consistency, but it's a logic/safety requirement being finalized in this phase,
  independent of the Phase 3/4 visual work.

### 5.3 — Concurrency / re-entrancy guards

- Disable "DRY RUN", "EXECUTE", checklist, and theme toggle while a run (dry or
  live) is in progress; re-enable only when the background task completes
  (success or failure) — prevents overlapping runs touching the same resources.

### 5.4 — Failure isolation

- Confirm (carried over from Phase 2.10) that one action throwing does not stop
  `ResetRunner` from attempting the remaining selected actions — the end-of-run
  summary should show exactly which actions succeeded, failed, or were skipped.

### 5.5 — "What changed" summary

- After a live run, show a compact modal or panel summarizing: actions executed,
  actions that need a restart, actions that failed (with a pointer to the log
  file path for full detail) — this is the last thing the user sees before
  closing the app, so it should be scannable, not a wall of text (the full detail
  already lives in the log panel and the log file).

## Testing procedures

- Verify log files are created correctly for both dry-run and live-run modes, and
  that content matches what the on-screen panel showed.
- Verify the confirmation dialog cannot be bypassed (no keyboard shortcut/Enter-key
  accident triggers Execute without the dialog).
- Simulate an action throwing an exception (temporarily, via a test stub) and
  confirm the run continues and reports the failure correctly rather than crashing
  the whole app.

## Important considerations

- Never silently swallow an exception without at least a `[FAIL]` log line with
  the exception message (not full stack trace in the UI panel — stack trace can go
  in the file log for the curious, but keep the on-screen line short).
- The confirmation dialog and log file are the two things standing between "misread
  a checkbox" and "accidentally renamed the PC" — do not treat this phase as
  optional polish.
