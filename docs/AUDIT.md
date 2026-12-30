# Phase 0 audit

**Date:** 2026-10-17
**Scope:** read only. Nothing under `src/`, `tests/` or the build configuration was changed to produce this.
**Fork:** `MrGautier256/traymirror`, remotes `upstream` (latticelabs-au) and `wrld` (gitWRLD999).

## Environment

| Item | Value |
|---|---|
| Windows | 25H2, build 26200.9711 (latest hotfixes KB5127690, KB5127648, KB5127647, installed 2026-10-15) |
| Installed SDKs | 3.0.100, 9.0.201. **No .NET 10 SDK.** |
| `dotnet --version` in this repo | Fails: `global.json` requests 10.0.302 and no matching SDK is installed |
| git | 2.52.0.windows.1 |
| gh | Logged in as `MrGautier256`, scopes `repo`, `workflow` |
| Monitors attached now | Two, not three. See question 1. |

Monitors as Windows reports them (physical pixels, per monitor V2):

| Device | Physical | Primary | Bounds | Work area | Scale |
|---|---|---|---|---|---|
| `\\.\DISPLAY2` | not yet mapped | yes | 0,0 1920x1080 | 0,0 1920x1032 | 100% |
| `\\.\DISPLAY1` | not yet mapped | no | 1920,0 1920x1080 | 1920,0 1920x1032 | 100% |

WMI sees exactly two active panels: one iiyama `PL2470H` (the GB2470HSU) and one AOC `24G2W1G5`. The second AOC is not currently attached or not active.

Taskbar settings from the registry: show taskbar on all displays is on (`MMTaskbarEnabled=1`, `MMTaskbarMode=0`, so buttons show on all taskbars), alignment is left (`TaskbarAl=0`), the taskbar is at the bottom and auto hide is off, transparency effects are on (`EnableTransparency=1`), and the system and apps use the dark theme.

## Sources and how they relate

| Source | Head | What it is |
|---|---|---|
| `origin/main` = `upstream/main` | `b7c219c` | Lattice Labs scaffold. Documentation and configuration only. |
| `wrld/main` | `e354a9f` | `b7c219c`, then `d73964f` (2026-09-09, author Kronys, which is the fork owner's own earlier attempt), then six commits by gitWRLD999 (2026-10-03) |
| `wrld/fix/win11-flyout-and-fullscreen-durability` | `e354a9f` | Identical to `wrld/main` |
| Upstream PR #6 (gitWRLD999) | `e354a9f` | Identical to `wrld/main`. Merging `wrld/main` is taking PR #6. |
| Upstream PRs #1 to #5 (Dependabot) | | GitHub Actions bumps only: `download-artifact` 4 to 8, `checkout` 6 to 7, `setup-dotnet` 5 to 6, `upload-artifact` 4 to 7, `cache` 4 to 6. CI passed on each, but only the `prose` job did real work, because the repo had no `traymirror.sln`. |
| Tag `v0.1.0` | `e354a9f` | gitWRLD999 release. Its assets (`traymirror-v0.1.0-win-x64.zip` and `SHA256SUMS.txt`) are not what `release.yml` produces, so they were built by hand. |

Size of the code: 40 source files and 10 test files, about 7,200 lines. `d73964f` brings about 7,300 lines and the six later commits change about 190.

### Build evidence for `wrld/main`

Built from a `git archive` copy in the session scratchpad, not in this working tree, with SDK 9.0.201 (wrld's `global.json` has no version and rolls forward to the latest major):

```
dotnet build -c Release --no-restore   Build succeeded. 0 Warning(s) 0 Error(s)
dotnet test -c Release --no-build      Passed! Failed: 0, Passed: 98, Skipped: 0, Total: 98 (net9.0)
dotnet format --verify-no-changes --severity error   exit 0
```

wrld's CLAUDE.md and CHANGELOG say 86 tests. The real count is 98: 65 `[Fact]` and 10 `[Theory]` with 33 `InlineData` rows. There is no U+2014 or U+2013 in any file of `wrld/main`, nor in any commit message on it, and no AI attribution trailer anywhere in its history.

## (a) Features by source

Status key: **done** means present in code and consistent with the spec, **partial** means present with gaps listed, **missing** means not in code. "Unverified" means nobody has run it on this machine yet; that happens in phase 3.

| Feature | Spec | wrld/main | Status and notes |
|---|---|---|---|
| DWM thumbnail mirror on each secondary | Phase 1 | `ThumbnailHost`, `SafeDwmThumbnailHandle` | **Done.** Every dwmapi P/Invoke returns `int` and is checked (`DwmApi.ThrowIfFailed`). `rcSource` is source relative (`TrayGeometry.ToSourceRelative`). Bug: `Apply` releases every thumbnail before it skips a hidden or full-screen mirror, and `ApplyFullScreenVisibility` later re-shows that window without one, so it is black until the next rebuild. |
| Tray boundaries over UIA | Phase 1 | `TrayBoundaryProbe` | **Done**, off the UI thread, with `TrayNotifyWnd` as a hard left floor. |
| Placement against the secondary clock, corner fallback | Phase 1 | `MirrorPlacement`, `MonitorTargets` (Core, tested) | **Done.** |
| Rebuild on `TaskbarCreated` | Phase 1 | `ShellWatcher` on a top-level `HwndSource` (not `HWND_MESSAGE`) | **Done.** The handles are released by the next `Apply`, not when the message arrives. If the strip then fails to resolve, stale handles stay registered behind hidden mirrors until a later success. |
| `WM_DISPLAYCHANGE`, working area `WM_SETTINGCHANGE` | Phase 1 | `ShellWatcher` | **Done** (`SPI_SETWORKAREA` only). |
| `WM_DPICHANGED` | Phase 1 | Message window and each mirror | **Partial.** The mirror ignores the suggested `RECT` in `lParam` and waits for a rebuild. |
| Session change, power resume | Not in spec | None | **Missing** (`WTSRegisterSessionNotification`, `WM_POWERBROADCAST`). |
| Rebuild coalescing | Phase 1 | `RebuildCoalescer` (Core, tested) | **Partial.** Driven by a `DispatcherTimer` that ticks every 100 ms for the whole life of the process. It does not poll the shell, but it wakes the UI thread ten times a second forever. It should become a one-shot timer started by the first request. |
| Tray change detection | Phase 1 | UIA structure-changed subscription | **Partial.** Subscribes to the whole `Shell_TrayWnd` subtree, so task button churn triggers full rebuilds, and every rebuild unregisters and re-registers every thumbnail. |
| Left click | Phase 2 | `TrayIconInvoker` (UIA `InvokePattern`), `SendInput` fallback | **Done.** The cursor does not move. |
| Right click, middle click, wheel | Phase 2 | `InputRouter.Send` (`SendInput`), cursor restored after 120 ms | **Done.** `WM_MBUTTONDOWN` is not swallowed, only the up event is routed. |
| Second click on an open flyout closes it | Not in spec | `MirrorController` | **Done** (dismissal within 24 px of the same icon). |
| Menu and flyout relocation | Phase 2, 4 | `MenuRelocator` | **Partial. This is the main defect.** See the relocation section below. |
| Overflow (hidden icons) flyout | Phase 3 | `fb083f4`: `EVENT_OBJECT_UNCLOAKED` hook, allow-list entry, centring branch | **Partial, unverified.** See (b). |
| Quick settings (`ControlCenterWindow`) | Phase 4 | Allow-list entry | **Partial, unverified.** The CHANGELOG says it is fixed in one section and in "Known limits" says it stays on the primary. |
| Language popup | Phase 4 | General shape rule (`Xaml_WindowedPopupClass` 328x105); host deliberately excluded | **Done** according to the CLAUDE.md measurement, unverified here. |
| Full-screen hiding | Not in spec | `FullScreenWatcher`, two out-of-process hooks, sweep per event | **Done.** Bug: the cached Explorer PID is never reset after an Explorer restart. |
| Taskbar visibility (auto hide) | Not in spec | `ShellWatcher` show/hide hook scoped to Explorer | **Done.** |
| Single instance | Not in spec | `Local\traymirror-single-instance` mutex | **Partial.** A second launch exits silently and does not signal the running instance. |
| Config `%APPDATA%\TrayMirror\traymirror.jsonc` | Phase 1 | `ConfigLoader` (source-generated `System.Text.Json`, comments skipped, trailing commas allowed) | **Done.** Unknown or misspelt keys are ignored without a warning. The config warnings are documented as also going to the tray tooltip, but they only reach the log. |
| Autostart | Phase 1 | `AutostartRegistry`, `HKCU\...\Run`, value `traymirror` | **Partial, buggy.** `startWithWindows` defaults to `true` and is re-applied at every launch, and the menu toggle does not write the config file. Turning autostart off from the menu therefore comes back on at the next start. |
| Tray menu | | `TrayIconHost` | **Done.** Reload config, Start with Windows, Open config file, Open diagnostics log, Exit, in that order. |
| `--probe` | | `TrayProbeReport`, writes `%TEMP%\traymirror-probe.txt` | **Done.** UIA failures inside the probe are dropped (it uses a null sink). |
| Diagnostics log | | `FileDiagnosticsSink`, `%TEMP%\traymirror.log` | **Partial.** 4 MiB and one `.1` generation, no levels, no header, and the sink is chosen at startup, so toggling `diagnosticsLog` needs a restart. A separate `%TEMP%\traymirror_crash.txt` is appended on every exit, unguarded, whatever `diagnosticsLog` says. |
| Global exception handling | | `Program.cs` | **Partial.** `DispatcherUnhandledException` logs but does not set `Handled`, so the process still dies. No `TaskScheduler.UnobservedTaskException`. `RebuildAsync` is fire and forget and catches only `Win32Exception` and `COMException`. |
| Manifest | | `app.manifest` | **Done.** `asInvoker`, PerMonitorV2 with the `true/pm` fallback, Windows 10/11 `supportedOS`. |
| CI | | `ci.yml` unchanged from upstream | **Done.** Its guards are now satisfied, so `build` and `format` do real work on wrld/main. |
| Release | | `release.yml` unchanged from upstream | **Unverified.** It has never run against real projects. |

### Relocation: why tray applications opened on the primary screen

This matches what the fork owner observed in the earlier attempt: each application needed its own special case.

`MenuRelocator.OnWinEvent` (`src/TrayMirror/Input/MenuRelocator.cs:300-365`) accepts the **first** window that passes `LooksLikeATrayFlyout` (lines 222-264) and then disarms. That test is either:

- a class allow-list (`#32768`, `Xaml_WindowedPopupClass`, `XamlExplorerHostIslandWindow`, `TopLevelWindowForOverflowXamlIsland`, `ControlCenterWindow`) that skips every position check, or
- a narrow shape rule: not taller than three quarters of the primary monitor, bottom edge 0 to 64 px above the primary taskbar, inside the taskbar's horizontal span, and narrower than half of it.

The ways a third-party window escapes this, all generic:

1. **Only the moment of showing is observed.** Many toolkits (Qt, Electron, WinForms, WPF) show the window and position it after `EVENT_OBJECT_SHOW`, or reuse an already visible window that they move on screen. Either way the rectangle at show time is not where the window ends up, or there is no show event at all, only `EVENT_OBJECT_LOCATIONCHANGE`, which is not hooked.
2. **No snap-back protection.** An application that repositions itself after being moved (animation, a DPI recalculation, or a placement computed from `Shell_NotifyIconGetRect`) goes straight back to the primary.
3. **One window per arming.** The first acceptable window consumes the arming. A host, a shadow or a transient window raised first leaves the real popup unmoved, and a cascading submenu is never followed.
4. **The shape rule is too specific.** Windows that open centred on the cursor, a little higher than 64 px, or wider than the rule allows are rejected and logged as "Ignored".
5. **Probable event filter bug, to confirm on this machine.** The callback drops any event whose `idObject` is not 0 (`OBJID_WINDOW`). If `EVENT_SYSTEM_MENUPOPUPSTART` arrives with `OBJID_CLIENT`, the menu hook never fires and `#32768` menus only work through the show hook.
6. **Too broad where it is not narrow.** The allow-list bypasses position, so any matching window from any process anywhere moves within the 1.5 s arm window. Every moved window is also made permanently `HWND_TOPMOST` (`SWP_SHOWWINDOW` with `HWND_TOPMOST`).
7. **Not testable.** The target position is computed in the shell (`TargetPosition`, lines 266-298), not in Core, so it has no tests. The offset is not rescaled when the mirror is scaled, and `HitTestTranslator.ToMirrorScreen`, written for this purpose, is unused.
8. **No cloaked check and no DPI re-anchoring** after a window lands on a monitor with a different scale.

Conclusion: the defect is in the decision and follow-up logic of one component. The hooks, the arming and the rest of the input path are sound, so they can be kept.

## (b) Design phases

| Phase | Status | Evidence |
|---|---|---|
| 1, mirror core | Done | Everything in the phase 1 rows above. Autostart and the coalescer timer need fixes. |
| 2, input routing | Done, with relocation partial | Invoke and `SendInput` paths are complete. Relocation covers only shell flyouts and windows that happen to fit the shape rule. |
| 3, overflow flyout | Partial | **The contradiction is explained by timing.** wrld's CLAUDE.md "Phase 3 is not done" was written in `d73964f` (2026-09-09). Overflow relocation arrived later in `fb083f4` (2026-10-03), and that is what the v0.1.0 notes describe. The code exists: the `EVENT_OBJECT_UNCLOAKED` hook, the allow-list entry and a centring branch. It has no cloaked filter, no follow-up if the island resizes, and no tests. Nobody has run it on this machine yet. |
| 4, flyout parity | Partial | Quick settings and the language popup are handled by the generic code and the allow-list. Third-party popups are the open gap described above. |

Other contradictions found in wrld's docs and comments, to fix in phase 8: `MenuRelocator` is documented as having two hooks but has three; it is documented as arming on right clicks but arms on every button; CLAUDE.md says build 26200 is 24H2 (it is 25H2); `ShellWatcher.cs:90-95` says the shell hides the taskbar for full screen while `FullScreenDetector.cs:11-13` says it does not; the CHANGELOG has two `### Fixed` sections and contradicts itself on quick settings; several members are documented as used but are not (`ToMirrorScreen`, `DwmQueryThumbnailSourceSize`, `BottomAppBarHeight`).

## (c) Target framework and the .NET decision

| Where | Says |
|---|---|
| `Directory.Build.props` (wrld) | `net9.0-windows10.0.22621.0` (changed in `a7f64ad`) |
| `global.json` (wrld) | no version, `rollForward: latestMajor` |
| `global.json` (upstream) | `10.0.302`, `rollForward: latestFeature` |
| wrld CLAUDE.md, README, `Directory.Packages.props` comment | .NET 10, SDK 10.0.302 |
| v0.1.0 release notes | .NET 9.0 |
| Design spec, decisions table | .NET 10, because it is LTS to November 2028 |

**Decision: .NET 10.** The spec chose it explicitly, .NET 9 is a standard-term release whose support ends on 10 November 2026 (three weeks from now), and every document except one release note already says .NET 10. Phase 2 restores the upstream `global.json` (10.0.302, `latestFeature`) and the `net10.0-windows10.0.22621.0` target.

This needs the **.NET 10 SDK, 10.0.302 or a later 10.0.3xx patch** installed first. Risk: `AnalysisLevel=latest-all` with the .NET 10 analysers may raise new warnings, which are errors here. Fixing them is part of phase 2.

Related: wrld set `RestorePackagesWithLockFile=false` while leaving `RestoreLockedMode` on in CI and a comment that says lock files are committed. Phase 2 restores the upstream intent: lock files on, `packages.lock.json` committed.

## (d) TODO, FIXME, stubs

None: no TODO, FIXME, HACK, `NotImplementedException` or stub in any file. The only "Phase 1/2/3" comments describe the stages of a rebuild, not unfinished roadmap items (`MirrorController.cs:216, 258, 268`). Unused code that looks finished but is not wired up: `HitTestTranslator.ToMirrorScreen`, `DwmApi.DwmQueryThumbnailSourceSize`, `MonitorInfo.BottomAppBarHeight`.

## (e) Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Generic relocation still misses some toolkit | Core requirement unmet for that app | Measure every row of the 4A matrix with `diagnosticsLog` and AccEvent before adding any class rule. Any class rule needs a comment citing the measurement. |
| Generic relocation moves an unrelated window | Visible misbehaviour | Arm only from a mirror click; accept only top-level, visible, uncloaked windows that appear on the primary near the tray inside the arm window; reject monitor-sized hosts and overlays; log every decision. |
| Moving a window dismisses it (focus loss) | Panel closes on open | `SWP_NOACTIVATE`, never `SWP_SHOWWINDOW`, never change the foreground. Left click stays on UIA Invoke. |
| `EnsureDefaultDesktop` leaks a desktop handle per call | Handle count grows with every rebuild and every left click | `CloseDesktop`, or drop the call where it cannot help (on the UI thread `SetThreadDesktop` fails once the thread owns windows). Measure with `tools/resources.ps1`. |
| Rebuild resumes after `Dispose` | Thumbnail registered after shutdown | Check `_disposed` after every await, and cancel in-flight rebuilds. |
| Process dies on a dispatcher exception | No degraded mode | Set `Handled`, hide mirrors, log and retry with a bound. |
| .NET 10 analysers add errors | Phase 2 takes longer | Fix them in code. Never suppress without an inline justification. |
| Mixed-DPI setups | Blurry icons, offset popups | Known limit (icons). Popup anchoring computed in Core in physical pixels and re-anchored once after `WM_DPICHANGED`. Your monitors are all 100%, so this needs a test change of scale. |
| Third monitor | Untested path | See question 1. Core already handles any number of secondaries. |

## (f) Recommended base

**`wrld/main` (`e354a9f`), merged into the fork as is, plus the five Dependabot bumps.**

Reasons: it builds clean, its 98 tests pass, `dotnet format` is clean, it respects the DWM, threading and no-injection invariants (no injection, no memory reads, no capture, no shell polling), and its defects are local. Rewriting it would throw away measured behaviour (UIA hit-testing quirks, the language popup host, quick settings' 0x0 popup, the full-screen rules) that took real effort to find.

What changes, component by component, to be justified in `PLAN.md`:

| Component | Action |
|---|---|
| `MenuRelocator` | **Partial rewrite** of the decision and follow-up logic: generic candidate rules, a session that stays armed while a relocated menu is open, `EVENT_OBJECT_LOCATIONCHANGE` snap-back with bounded corrections, no `HWND_TOPMOST`, cloaked check, `idObject` filter fixed. Hook registration and the arming API are kept. |
| Anchor calculation | **Moved to Core** (new pure type, tested), replacing `TargetPosition`. |
| `MirrorController` | Targeted fixes: keep thumbnails across hide and show, one-shot coalescer timer, dispose guard. |
| `NativeMethods.EnsureDefaultDesktop` | Fix the handle leak. |
| `Program.cs` | Global handlers, degraded mode, signal to the existing instance. |
| `FileDiagnosticsSink` | Levels, header, three generations, warnings always on. |
| `AutostartRegistry` and config | The menu toggle writes the config, launch stops overwriting it. |
| Everything else | Kept. |

## (g) Questions

1. **Third monitor.** Only two panels are attached right now (iiyama PL2470H and one AOC 24G2W1G5). Is the second AOC disconnected, switched off, or on another input? When all three are connected, which one is primary, and how are they arranged left to right?
2. **Which one is primary today?** `\\.\DISPLAY2` (primary, left) and `\\.\DISPLAY1` (right): is the primary the iiyama or the AOC?
3. **Tray applications.** Which applications are in your tray today, and which ones opened on the primary screen in the earlier attempt? The 4A matrix names kDrive, OneDrive and "a classic Win32 app such as Discord or Steam".
4. **Applications that open a full window, not a popup.** Clicking the Discord or Steam icon opens the application's main window wherever it was last placed. Should traymirror move that window onto the screen you clicked, or only move popups, menus and flyouts? Moving main windows is a larger, riskier behaviour.
5. **SDK.** May I ask you to install the .NET 10 SDK (10.0.302 or later in the 10.0.3xx band) before phase 2? Phase 2 cannot start without it.
6. **Language indicator and battery.** Is there an input language indicator in your tray? This is a desktop, so presumably no battery?
