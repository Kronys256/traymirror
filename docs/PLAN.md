# Plan

**Date:** 2026-10-17
**Status:** awaiting approval. Nothing below is started until the fork owner approves this file.
**Inputs:** `docs/AUDIT.md` (phase 0), the brief, `docs/specs/2026-08-10-traymirror-design.md`.

## Target configuration

| Item | Value |
|---|---|
| Windows | 25H2, build 26200 |
| Usual layout | Two monitors: iiyama GB2470HSU primary on the left (`\\.\DISPLAY2`, 0,0), AOC 24G2W1G5 secondary on the right (`\\.\DISPLAY1`, 1920,0), both 1920x1080 at 100% |
| Occasional layout | A second iiyama as a third monitor. Not attached today, so the three-monitor rows of the test matrix wait until it is. |
| Taskbar | On all displays, left aligned, bottom, no auto hide, transparency on, dark theme |
| Tray today | Steam, kDrive, a sync icon, the microphone privacy indicator, the input language indicator (FRA), network, volume, and about 13 icons in the overflow flyout. `--probe` in phase 3 records their exact UIA names. |

## Scope decision that shapes phase 4

Relocation targets **small menus and popups that open above the tray**: `#32768` menus, shell flyouts and the popups applications draw near their icon. It **never moves an application's main window** (for example Steam or Discord opening their library or chat window). This was the fork owner's answer to audit question 4, and it is what makes a generic rule safe: a main window has a caption or is resizable and shows in the taskbar, and a tray popup has neither.

## Integration strategy

1. Branch `integrate/base` from `main` (`b7c219c`).
2. Merge `wrld/main` with `--no-ff`. `wrld/main` descends from `b7c219c`, so there are no conflicts, and the merge keeps the original commits and their authors (Kronys, gitWRLD999) instead of squashing them. Their old commit messages (for example `miror in taskbar`) stay as they are, because rewriting them would rewrite authorship.
3. Cherry-pick the five Dependabot commits (upstream PRs #1 to #5) one by one, keeping Dependabot as the author.
4. Everything after that is new commits on top.

One branch per phase after phase 2 (`phase/3-mirror`, `phase/4-relocation`, and so on), each starting from the previous one. `main` moves only when the fork owner says so. Nothing is pushed without the owner's explicit agreement.

Before every commit: `tools/verify.ps1` (once it exists), then `git log -1 --format=%B` to check that the message has no AI attribution and no U+2014.

## Phase 2: integration and green build

| # | Commit | Files |
|---|---|---|
| 1 | `docs: record the phase 0 audit and the integration plan` | `docs/AUDIT.md`, `docs/PLAN.md`, `docs/PROGRESS.md` |
| 2 | Merge commit: `chore: merge the gitWRLD999 fork as the integration base` | Whole tree |
| 3 to 7 | The five Dependabot commits, unchanged | `.github/workflows/*.yml` |
| 8 | `build: target .NET 10 and restore the pinned SDK` | `global.json` (10.0.302, `latestFeature`), `Directory.Build.props` (`net10.0-windows10.0.22621.0`), plus any code fix the .NET 10 analysers demand. If the fixes are large, they go in their own `fix:` commit just before this one. |
| 9 | `build: restore nuget lock files` | `Directory.Build.props` (`RestorePackagesWithLockFile=true`, `RuntimeIdentifiers=win-x64` so the release's `-r win-x64` publish passes locked mode), three `packages.lock.json` |
| 10 | `docs: add fork notes to CLAUDE.md` | `CLAUDE.md`, see below |
| 11 | `docs(changelog): credit the integrated sources` | `CHANGELOG.md`: Kronys for `d73964f`, gitWRLD999 for the v0.1.0 commits, Dependabot for the action bumps, Lattice Labs for the scaffold |
| 12 | `build: add local verification and diagnostic scripts` | `tools/verify.ps1`, `tools/check-prose.ps1`, `tools/screenshot.ps1`, `tools/resources.ps1` |

The manifest already meets the brief (PerMonitorV2, `asInvoker`, Windows 10 and 11 `supportedOS`), so it is not touched.

**CLAUDE.md.** wrld's file is kept word for word, and a "Fork notes" section is appended with: the fork's origin and the integrated sources, the target configuration above, links to `PLAN.md` and `PROGRESS.md`, and a short **corrections** list for statements above it that the audit found to be wrong (98 tests not 86, three relocation hooks not two, build 26200 is 25H2, phase 3 code exists since `fb083f4`). Correcting the list rather than editing the text keeps the file as it was written while stopping a later session from trusting the stale lines. The text above the notes is reworked only in phase 8, and only with approval.

**Scripts.** None of them is called by the application, and none lives in `src/`.

- `verify.ps1`: restore, Release build, test, format check, `check-prose.ps1`. Stops at the first failure.
- `check-prose.ps1`: U+2014 in `*.md` and `docs/**`, exactly like the CI `prose` job, plus U+2014 in every tracked file and U+2013 in prose, both reported as a separate warning section so nobody mistakes them for what CI checks.
- `screenshot.ps1`: one-off capture of each monitor plus a crop of its bottom 100 px into `%TEMP%\traymirror-shots`. The process is made per monitor DPI aware so the captures are in physical pixels, and `-DelaySeconds` lets a panel be opened before the capture.
- `resources.ps1`: handle count, GDI and USER objects (`GetGuiResources`), threads and working set for the running traymirror, with `-Save` and `-Compare` for before and after runs.

**Exit criteria.** The output of `dotnet restore`, `dotnet build -c Release` (0 warnings, 0 errors), `dotnet test -c Release` (with the count), `dotnet format --verify-no-changes --severity error` (exit 0) and `tools/check-prose.ps1` (empty), all pasted. In addition, `dotnet publish -r win-x64` with `CI=true` runs locally to prove that locked mode and the release command agree.

## Phase 3: mirror on this machine

- Build, run `traymirror.exe --probe`, read and comment `%TEMP%\traymirror-probe.txt`.
- Start the app with `diagnosticsLog: true`, capture with `tools/screenshot.ps1`, and read the PNGs: one mirror on the AOC, flush against its clock, the right width, live (the microphone indicator is a good animation check).
- Settle the open measurement from the audit: whether `EVENT_SYSTEM_MENUPOPUPSTART` arrives with `idObject` 0. A temporary log line in a local build answers it, and the answer goes in `PROGRESS.md`.
- Baseline the current relocator: for each tray app, click from the mirror and record what the log says ("Relocated" or "Ignored", with class and rectangle). That baseline is the "before" for phase 4.
- Fix anything specific to this configuration as `fix(...)` commits.

**Exit criteria:** the commented probe report, the analysed screenshots, the baseline table in `docs/TEST-MATRIX.md`, and an MVP checklist run by the owner.

## Phase 4: relocation that works for every tray popup

### Why this is a partial rewrite of MenuRelocator

The audit (relocation section) shows the gap is the decision and follow-up logic: only the moment of showing is observed, the first acceptable window ends the session, nothing catches a window that moves itself back, and the shape rule fits shell flyouts rather than application popups. The hook registration, the arming call from `MirrorController`, and the input path are kept as they are. **This rewrite of a component is the one change that needs explicit approval.**

### New pieces in Core (pure, tested)

| Type | Job |
|---|---|
| `TrayIconLayout` | Icon rectangles on the primary from the probe's UIA snapshot, already fetched at every rebuild. It maps a mirror click to the clicked icon's rectangle on the primary and on the mirror, with no extra UIA call on the click path. |
| `PopupCandidate` | A plain record of what the shell reads about a window: class, rectangle, style and extended style, owner, process ID, cloaked, visible, the event that produced it. |
| `PopupPolicy` | Decides **ignore (with a reason)** or **relocate**. Generic rules, in order: top level and not `WS_CHILD`; visible, not cloaked, not empty; not this process; not a main window (has `WS_CAPTION` or `WS_THICKFRAME` and is not `WS_EX_TOOLWINDOW`); not a host or overlay (`WS_EX_TRANSPARENT`, or covers 90% or more of a monitor, with the measured `ControlCenterWindow` exception); appeared on the primary monitor; near the clicked icon (its rectangle, grown by a named margin, touches the band between the icon and the top of the bottom third of the primary monitor). Each rule has a named constant and a test. |
| `PopupAnchor` | Computes the final rectangle in physical pixels. Vertical: bottom edge above the target taskbar, keeping the gap the app chose (bounded). Horizontal: if the popup was flush with the primary work area's right edge (quick settings, notifications), flush with the target's right edge; otherwise it keeps its offset from the clicked icon's centre, measured on the primary and applied to the mirrored icon. The result is always clamped inside the target work area: never across two monitors, never under the taskbar. Tests: target monitor to the left, right and above, negative coordinates, popup wider or taller than the room left, different taskbar heights. |
| `RelocationSession` | Clock-driven state machine with an injected clock: armed by a mirror click with { target monitor, clicked icon rectangles, click kind, timestamp }. It accepts **every** qualifying window inside the arm window (`ArmWindow = 1500 ms`), not just the first. It stays open while a relocated `#32768` menu is open, so cascading submenus follow, and while a relocated overflow flyout is open, so a popup opened from an icon inside it also follows. It tracks each moved window for snap-back (`SnapBackWindow = 1000 ms`, `MaxCorrections = 3`). It never arms from a click on the real primary taskbar. |

### Shell changes

- `MenuRelocator` becomes a thin adapter: WinEvent callback, then `PopupCandidate`, then the session and the policy, then `SetWindowPos`.
- **Hooks:** the existing three (`EVENT_SYSTEM_MENUPOPUPSTART`, `EVENT_OBJECT_SHOW`, `EVENT_OBJECT_UNCLOAKED`), all `WINEVENT_OUTOFCONTEXT`.
  - Added only while a session is armed: `EVENT_OBJECT_LOCATIONCHANGE`, for windows that are shown first and positioned afterwards, or reused and moved on screen without a show event.
  - Added only while a moved window is being watched: one `EVENT_OBJECT_LOCATIONCHANGE` hook per moved window, scoped to its process and thread.
  - Both are removed as soon as their window ends. The `idObject` filter is fixed according to the phase 3 measurement.
- **Move:** `SetWindowPos(hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER)`, called directly in the callback. No `HWND_TOPMOST`, no `SWP_SHOWWINDOW`, no change to the foreground. If a measured case needs a z-order change (the overflow flyout under the secondary taskbar is the likely one), it is added for that case only, with a comment citing the measurement.
- **DPI:** if the window resizes after landing on a monitor with a different DPI, the snap-back hook sees it and re-anchors once with the new size.
- **Log** for each decision: class, process ID and name, original rectangle, final rectangle, latency from click to move, the rule that rejected it if any, every snap-back correction.
- **Overflow flyout (4B):** check open, relocate, close on second click; the session extension above covers popups opened from inside it. The language popup and quick settings stay on the measured rules from wrld's CLAUDE.md.
- **Class-specific rules:** only after a measurement (log, AccEvent or Spy++) shows the generic rules cannot handle a window. Each one carries a comment citing the measurement, and each is listed in `docs/TEST-MATRIX.md`.

### Commits (indicative)

`feat(tray): expose icon rectangles from the boundary probe`, `feat(input): add popup policy and anchor to core`, `feat(input): add the relocation session state machine`, `refactor(input): drive MenuRelocator from the core policy`, `feat(input): follow popups that move after showing`, `feat(input): correct popups that snap back to the primary`, `fix(input): stop forcing relocated windows topmost`. Each is green on its own.

### Exit criteria

New Core tests for the policy, anchor, session, layout and hit-test cases (`stripPaddingRight`, bounds, margins). The 4A matrix in `docs/TEST-MATRIX.md` with one row per tray app found by the probe, plus volume (left, right, wheel), network, microphone, language, the overflow chevron and an icon inside it. Each row has a screenshot and its log line. The owner runs it on the AOC, on the third monitor when attached, and on the real primary taskbar, where nothing must move.

## Phase 5: multi-monitor, DPI and lifecycle

- Fixes from the audit:
  - keep thumbnails across hide and show (no black mirror after full screen);
  - release handles when `TaskbarCreated` arrives;
  - reset the cached Explorer PID;
  - stop `Apply` after `Dispose` and cancel rebuilds in flight;
  - close the desktop handle `EnsureDefaultDesktop` leaks;
  - replace the permanent 100 ms coalescer tick with a one-shot timer;
  - narrow the UIA structure subscription to the notification area if measurement shows it can be, otherwise filter the events in the handler.
- Add:
  - `WTSRegisterSessionNotification` with `WM_WTSSESSION_CHANGE` (lock, unlock, RDP, user switch) and `WM_POWERBROADCAST` (resume), each handler triggering the same idempotent rebuild;
  - use of the `lParam` rectangle in `WM_DPICHANGED`;
  - a second instance signalling the first through a named event, so the first rebuilds and logs it, instead of exiting silently;
  - `--stress-rebuild N` under `#if DEBUG` only.
- **Exit criteria:** Core tests for the rebuild state machine and the coalescer; `tools/resources.ps1` before and after 50 forced rebuilds, stable within a few units; the owner runs the lifecycle matrix (Explorer restart, which the owner triggers; unplug and replug; changing the primary; lock; sleep; full screen on each monitor; auto hide; light and dark; transparency on and off).

## Phase 6: logging and error handling

- `FileDiagnosticsSink`:
  - levels, with Warning and above always written even when `diagnosticsLog` is false;
  - timestamps and a header with the Windows build and app version;
  - three generations instead of one;
  - applying a config reload without a restart.
- The separate crash file goes away in favour of that log.
- Global handlers:
  - `DispatcherUnhandledException` sets `Handled`, hides the mirrors, logs, and schedules a bounded retry;
  - add `TaskScheduler.UnobservedTaskException`;
  - `AppDomain.UnhandledException` logs.
- The rebuild retry and degrade policy moves into Core behind an injectable probe delegate, so a test can throw from the "UIA probe" and assert that the supervisor stays alive, logs, and retries five times one second apart.
- No network telemetry.

## Phase 7: packaging and CI

- Check `ci.yml` and `release.yml` against the projects as they now exist. Job names stay as they are.
- Autostart:
  - the menu toggle writes `startWithWindows` to the config;
  - launch applies the config instead of overwriting the user's choice;
  - turning it off deletes the `Run` value;
  - `IsEnabled` checks the path.
- A signing step with `azure/artifact-signing-action@v2`, guarded by a condition on its secrets so it is skipped while they are absent, and a winget manifest template in `packaging/winget/`. Neither is mentioned as existing in any user-facing document until it really signs or is really published.
- **Exit criteria:** the owner pushes a test branch and a test tag; the workflows are green, the artifacts download, and `Get-FileHash` matches `SHA256SUMS.txt`.

## Phase 8: documentation

README (install, config, honest limits: no tooltips, blur across different DPIs, no acrylic tint, the cursor jumps on right click, RDP not guaranteed; troubleshooting with `--probe` and `diagnosticsLog`; the tested matrix), `CHANGELOG.md`, `docs/TEST-MATRIX.md`, `docs/ARCHITECTURE.md` (visual path and input path), and the stale passages in CLAUDE.md, with approval. **Exit criterion:** the owner installs and uses the app from the README alone.

## Risks to watch during the work

| Risk | Where | Response |
|---|---|---|
| .NET 10 analysers turn into many errors | Phase 2 | Fix in code in a separate commit; no suppression without an inline reason |
| Some toolkit opens popups no generic rule recognises | Phase 4 | Measure first, then a documented class rule as a last resort |
| A popup closes when moved | Phase 4 | `SWP_NOACTIVATE` and no foreground change; if one still closes, record it in `TEST-MATRIX.md` and propose an approach before coding it |
| The armed `LOCATIONCHANGE` hook is noisy | Phase 4 | Installed only for 1.5 s after a mirror click, filtered on `OBJID_WINDOW` before any other work |
| A move is accepted for an unrelated window | Phase 4 | Proximity to the clicked icon, main-window exclusion, the bounded session, and a log line for every move |
