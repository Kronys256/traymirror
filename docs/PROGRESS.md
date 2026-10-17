# Progress

Working log for the fork, so a new session can resume without rediscovering anything.

## Current phase

Phase 0 approved 2026-10-17. Phase 1 approved 2026-10-17, including the partial rewrite of
`MenuRelocator`. Phases 2 and 3 approved 2026-10-17. Phase 4 (relocation) approved 2026-10-17 on
branch `phase/4-relocation`. Phase 5 (multi-monitor, DPI and lifecycle) implemented
on `phase/5-lifecycle`, waiting for the owner's lifecycle checklist (`docs/TEST-MATRIX.md`) and
"OK phase 5". Nothing pushed. The full relocation matrix is to be re-run once no full-screen video
is playing on the primary (the run during one was contaminated and is not counted). Results in `docs/TEST-MATRIX.md` (after phase 4, and the
full-screen section). The owner allowed Claude to stop and restart traymirror itself and to run
`tools/matrix.ps1` without asking each time.

Decided after phase 4 (see the decisions table):
- Explorer's XAML popups (volume context menu, input language tooltip) cannot be relocated: the
  shell re-anchors them within milliseconds. Documented limit unless the owner wants a different
  approach.
- With a full-screen application on the primary, quick settings opened from a mirror brings the
  primary taskbar up over it until the user clicks back. The only remaining fix found is
  `AttachThreadInput` with the panel's thread, which Microsoft discourages and which could block
  the UI thread; not done without the owner's decision.
- KDriveProgress (the owner's own app) reopens its window where it last was.

Phase 3 result: the mirror is correct as is
(268x48 at (3494,1032), flush against the AOC's clock, live), so no configuration-specific fix was
needed. The relocation baseline and the measured facts are in `docs/TEST-MATRIX.md`.

Carried into phase 4 from the baseline (all handled in phase 4, apart from the limits listed above
and the `FullScreenWatcher` item, which stays for phases 5 and 6):
- `EVENT_SYSTEM_MENUPOPUPSTART` arrives with `idObject = -4`, so the current filter drops it.
- XAML popups are shown at 0x0 and sized later; Chromium and CEF menus overlap the taskbar.
- The KDriveProgress right click (row 7) left no trace in the log; instrument it.
- Wheel on the volume icon: the cursor jumps to the primary and the volume tooltip shows there.
  Options to put to the owner: keep it as a documented limit, or change the volume through the
  Core Audio API (`IAudioEndpointVolume`, documented) with no cursor jump.
- `FullScreenWatcher` treats a window spanning the whole virtual desktop (ShareX's overlay) as full
  screen on every monitor, and logs every sweep instead of only changes (phase 5 and 6).

Phase 2 result:

(2026-10-17, SDK 10.0.402) restore, Release build with 0 warnings and 0 errors,
98 tests passed on net10.0, `dotnet format --verify-no-changes --severity error` exit 0,
`git grep -P "\x{2014}"` over tracked files empty, and no U+2014 in any commit message on the
branch. With `CI=true`, the locked restore and both `release.yml` publish commands succeed.

Deviation from PLAN.md: the `tools/` commit went before the CLAUDE.md fork notes, because the notes
name `tools/verify.ps1` and no commit should describe a file that does not exist yet.

Answers to the audit questions (2026-10-17): usually two monitors, iiyama primary and AOC secondary, sometimes a second iiyama as a third; every tray app that had no dedicated code failed to relocate in the earlier attempt; relocate small menus and popups only, never main windows; an input language indicator is present; the owner will install the .NET 10 SDK.

## Decisions

| Date | Decision | Why |
|---|---|---|
| 2026-10-17 | Base is `wrld/main` (`e354a9f`), which equals upstream PR #6 | Builds clean, 98 tests pass, invariants respected; defects are local. Fork owner agreed to reuse it as long as it is fixed. |
| 2026-10-17 | Target .NET 10 (restore upstream `global.json` 10.0.302 `latestFeature`) | Spec decision; .NET 9 support ends 2026-11-10 |
| 2026-10-17 | Relocation becomes generic, not per application | The earlier attempt needed per-application code; see AUDIT.md, relocation section |
| 2026-10-17 | Phase 4 approved; Explorer's re-anchored XAML popups stay a documented limit | Explorer moves them back within 2 to 8 ms; nothing short of injection changes that |
| 2026-10-17 | The primary taskbar over a full-screen application after quick settings stays a documented limit; no `AttachThreadInput` | The owner chose not to risk blocking the UI thread for it |

## Open problems

- For phase 4: `fb083f4` says the overflow flyout is moved with `HWND_TOPMOST` and
  `SWP_SHOWWINDOW` on purpose, "without breaking DirectComposition rendering". Measure that case
  before removing topmost from it; the plan drops topmost for every other window.
- For phase 8: CHANGELOG still has two `### Fixed` sections and contradicts itself on quick
  settings (inherited from `d73964f`).

- The occasional third monitor is not attached, so three-monitor tests wait for it.

## Local setup done

- Remotes `upstream` and `wrld` added and fetched.
- `.claude/settings.local.json` created and excluded through `.git/info/exclude`.
- .NET SDK 10.0.402 installed by the owner on 2026-10-17 (`dotnet --version` reports 10.0.402).
