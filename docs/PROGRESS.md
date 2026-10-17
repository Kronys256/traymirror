# Progress

Working log for the fork, so a new session can resume without rediscovering anything.

## Current phase

Phase 0 approved 2026-10-17. Phase 1 approved 2026-10-17, including the partial rewrite of `MenuRelocator`. Phase 2 approved 2026-10-17. Phase 3 (mirror on the test machine) done on branch
`phase/3-mirror`, waiting for "OK phase 3". Nothing pushed. Result: the mirror is correct as is
(268x48 at (3494,1032), flush against the AOC's clock, live), so no configuration-specific fix was
needed. The relocation baseline and the measured facts are in `docs/TEST-MATRIX.md`.

Carried into phase 4 from the baseline:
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
