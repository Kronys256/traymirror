# Progress

Working log for the fork, so a new session can resume without rediscovering anything.

## Current phase

Phase 0 approved 2026-10-17. Phase 1 approved 2026-10-17, including the partial rewrite of `MenuRelocator`. Phase 2 (integration and green build) in progress on branch `integrate/base`.

Answers to the audit questions (2026-10-17): usually two monitors, iiyama primary and AOC secondary, sometimes a second iiyama as a third; every tray app that had no dedicated code failed to relocate in the earlier attempt; relocate small menus and popups only, never main windows; an input language indicator is present; the owner will install the .NET 10 SDK.

## Decisions

| Date | Decision | Why |
|---|---|---|
| 2026-10-17 | Base is `wrld/main` (`e354a9f`), which equals upstream PR #6 | Builds clean, 98 tests pass, invariants respected; defects are local. Fork owner agreed to reuse it as long as it is fixed. |
| 2026-10-17 | Target .NET 10 (restore upstream `global.json` 10.0.302 `latestFeature`) | Spec decision; .NET 9 support ends 2026-11-10 |
| 2026-10-17 | Relocation becomes generic, not per application | The earlier attempt needed per-application code; see AUDIT.md, relocation section |

## Open problems

- The occasional third monitor is not attached, so three-monitor tests wait for it.

## Local setup done

- Remotes `upstream` and `wrld` added and fetched.
- `.claude/settings.local.json` created and excluded through `.git/info/exclude`.
- .NET SDK 10.0.402 installed by the owner on 2026-10-17 (`dotnet --version` reports 10.0.402).
