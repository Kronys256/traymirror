# Test matrix

Each row records what was clicked, where the result appeared, and the log line that explains it.
"Before" is the code as merged in phase 2 (`wrld/main` plus the .NET 10 retarget). Phase 4 adds an
"after" column.

## Machine

Windows 11 25H2, build 26200. Primary `\\.\DISPLAY2` is the iiyama, 1920x1080 at (0,0). Secondary
`\\.\DISPLAY1` is the AOC, 1920x1080 at (1920,0). Both are at 100%. The taskbar is on all displays,
left aligned, with transparency on and the dark theme.

## Phase 3 mirror check (2026-10-17)

`traymirror --probe` resolved the strip from x=1566 (the overflow chevron) to x=1834 (the clock):
268x48, via the UIA contiguous run, and the `TrayNotifyWnd` floor agrees at 1566. The AOC's clock
starts at x=3762.

The log placed the mirror at `(3494,1032)-(3762,1080) 268x48`, flush against the AOC's clock. The
screenshot shows the same eight icons as the primary tray, in the same order: chevron, Steam,
Discord, Windows Update, KDriveProgress, input language, network, volume. Discord's notification
badge appears live in the mirror.

## Relocation baseline, before phase 4 (2026-10-17)

The owner clicked each icon on the mirror on the AOC and reported where the result opened. The log
was read with a temporary line that records every raw WinEvent while the relocator is armed. That
line was not committed.

| # | Icon (process) | Action | Opened on | Window seen by the relocator | Decision and cause |
|---|---|---|---|---|---|
| 1 | Volume (shell) | Left | AOC | `ControlCenterWindow` 384x1032 | Relocated to (3456,0). On the allow list. |
| 2 | Volume (shell) | Right | **iiyama** | `Xaml_WindowedPopupClass` **0x0** | Ignored: the popup is shown empty and sized afterwards, so the shape test sees nothing. |
| 3 | Volume (shell) | Wheel | n/a | none (the wheel does not arm) | Volume changes. The cursor visibly jumps to the iiyama and the volume tooltip shows there: the `SendInput` route has to put the cursor on the real icon. |
| 4 | Network (shell) | Left | AOC | `ControlCenterWindow` | Relocated. |
| 5 | Input language (shell) | Left | **iiyama** | `Shell_InputSwitchDismissOverlay` 3840x1080, `Shell_InputSwitchTopLevelWindow` 1920x1080, `DesktopWindowContentBridge`, then `Xaml_WindowedPopupClass` **0x0** | The host and the overlay are rightly ignored, but the real list is also shown at 0x0, so it is ignored. On an earlier build it was measured at 328x105 when shown. |
| 6 | KDriveProgress (WinForms) | Left | AOC | `WindowsForms10.Window.8.app...` 516x599 already at (3312,421) | Ignored, but not needed: the app places its popup near the cursor, and UIA Invoke leaves the cursor on the mirror. |
| 7 | KDriveProgress (WinForms) | Right | **iiyama** | nothing logged | Unexplained: no routed right-click and no window in the log. To instrument in phase 4. |
| 8a | Steam (CEF in `SDL_app`) | Left | AOC | `Chrome_RenderWidgetHostHWND` 208x456 at (3547,604) | Not moved: Steam opens its menu at the cursor, which Invoke leaves on the mirror. |
| 8b | Steam | Right | **iiyama** | `SDL_app` first at **(32767,32767)**, then `Chrome_RenderWidgetHostHWND` 208x456 at (1611,600)-(1819,1056) | Ignored: opened at the cursor, its bottom edge (1056) overlaps the taskbar (top 1032), and the gap rule rejects a negative gap. Its host is also shown off screen first and positioned afterwards. |
| 9 | Discord (Chromium) | Right | **iiyama** | `Chrome_WidgetWin_1` 268x218 at (1616,867)-(1884,1085) | Ignored: the same overlap. |
| 10 | Windows Update (shell) | Right | AOC | `#32768` 292x82 | Relocated to (3548,950), through `EVENT_OBJECT_SHOW`. |
| 11 | Overflow chevron (shell) | Left | AOC | `TopLevelWindowForOverflowXamlIsland` 234x154 | Relocated to (3397,870). |
| 11b | Inside the overflow flyout | Right on an icon | not reported | ShareX (`WindowsForms10...211bec8`) raised a 3840x1080 window over both monitors | `FullScreenWatcher` hid both mirrors for 2 s and wrote about 50 lines in 80 ms. |
| 12 | Steam on the real primary taskbar | Right | iiyama | none | Correct: a click on the real taskbar does not arm the relocator. |

## Facts measured in this session

- **`EVENT_SYSTEM_MENUPOPUPSTART` arrives with `idObject = -4` (`OBJID_CLIENT`) and `idChild = -45`.**
  The callback drops every event with a non-zero `idObject` or `idChild`, so this hook has never
  delivered anything. `#32768` menus are caught only through `EVENT_OBJECT_SHOW`, which arrives
  with `idObject = 0`.
- `EVENT_OBJECT_SHOW` also arrives for `Windows.UI.Input.InputSite.WindowClass` children with
  positive, increasing `idObject` values (6911, 6912, and so on). The filter rightly drops them.
- XAML popups (the volume context menu, the input language list) are shown at 0x0. Their size and
  position arrive later, so judging a window only when it is shown cannot work for them.
- Chromium and CEF menus (Discord, Steam) open at the cursor and overlap the taskbar.
- An app that positions its popup from the cursor already opens on the mirror's monitor when the
  click is delivered through UIA Invoke (KDriveProgress, Steam's left click). An app that positions
  from the icon's rectangle (the shell flyouts, OneDrive, and kDrive in the older log) opens on the
  primary.
- From the log of the earlier attempt (2026-09-09 to 2026-10-17): OneDrive
  (`OneDriveReactNativeWin32WindowClass` 360x640) and kDrive (`Qt623QWindowIcon` 440x575) were
  relocated. A `Chrome_WidgetWin_1` 391x26 at x=45, far from the tray, was **relocated by mistake**.
  The tray strip was re-read about 400 times a day.

## Relocation after phase 4 (2026-10-17)

Run with `tools/matrix.ps1` on the test machine, which clicks the mirror itself, diffs the visible
windows, captures the screen before and after closing, and samples the popup every 5 ms while it
closes. Rows marked "owner" were also checked by hand. "Before" is the baseline above.

| # | Icon | Action | Before | After | Evidence |
|---|---|---|---|---|---|
| 1 | Volume | Left | Secondary, needed three clicks to close | **Secondary, closes on the second click** (Escape) | log, screenshots |
| 2 | Volume | Right | Primary | **Primary (limit)**: Explorer re-anchors the XAML menu to the real taskbar 2 to 8 ms after each move; traymirror now gives up after one correction instead of fighting | log `Anchored` |
| 3 | Volume | Wheel | Cursor jumped to the primary, tooltip there | **Volume changes, cursor never moves**, no tooltip (owner's choice) | log, owner |
| 3b | Network | Wheel | n/a | Volume changes; Windows does the same on the real network icon | owner |
| 4 | Network | Left | Secondary, three clicks to close | **Secondary, closes on the second click** | log, screenshots |
| 5 | Input language | Left | Primary | **List on the secondary**; the language tooltip stays on the primary (same XAML re-anchoring as row 2) | screenshot, owner |
| 6 | KDriveProgress | Left | Secondary | Secondary. Note: clicking its real icon on the primary also opens it on the secondary, because the app reopens its window where it last was; traymirror does not move that window (it is a main window: caption, `WS_EX_APPWINDOW`) | log, owner |
| 7 | KDriveProgress | Right | Primary | **Secondary** | harness, owner |
| 8 | Steam | Right | Primary | **Secondary**, no flash on closing (it moves itself back as it closes and is put back) | harness samples, owner |
| 9 | Discord | Right | Primary | **Secondary** | harness, owner |
| 10 | Windows Update | Right | Secondary | Secondary | harness, owner |
| 11 | Overflow chevron, then Bluetooth inside it | Left, right | Secondary | Secondary, closes on the second click | harness, owner |
| 12 | Steam on the real primary taskbar | Right | Primary | Primary, nothing armed, nothing moved | harness, owner |

## With a full-screen application on the primary (2026-10-17)

A full-screen video in Opera on the iiyama, traymirror on the AOC.

| Case | Result |
|---|---|
| Quick settings from the mirror | Opens on the secondary and closes on the second click. **Limit:** the primary taskbar comes up over the video while the panel is open, and stays up after it closes until the user clicks back into the video or any other window. The shell hides the taskbar only while something other than itself has the foreground; the panel takes the foreground and returns it to the shell, and `SetForegroundWindow` is refused while the panel is open, so traymirror cannot give it back. The log line for the dismissal records this. |
| Overflow flyout from the mirror | Opens on the secondary, closes on the second click, foreground handed back. |
| Right click on the mirror | **Not routed** while the primary taskbar is covered, because the synthesised click would land on the full-screen application. Logged as such. |
| Mirror itself | Stays visible, as designed (full screen on the primary does not hide the secondary's mirror). The tray strip read failed three times while the video went full screen and recovered through the bounded retry within about 4 s. |

## Endurance, phase 5 (2026-10-17)

Debug build with `--stress-rebuild N`: N forced rebuilds back to back, alternating a session change
and a taskbar recreation (each releases and re-registers every thumbnail and probes the tray), then
a full garbage collection. Counts from `tools/resources.ps1` and `tools/handle-census.ps1`.

| Run | Handles | Events | GDI | USER | Threads | Private memory |
|---|---|---|---|---|---|---|
| 300 rebuilds, no final GC | 1516 to 1955, about +1.2 per rebuild | not split | 27 to 27 | 35 to 38 | 23 to 21 | 95 to 164 MB, levelling off (+60, +6, +3 per 100) |
| 200 rebuilds, then a full GC | 1516 to 1548 (+32) | +16 | 27 to 27 | stable | +8 | about 164 MB |
| 400 rebuilds, then a full GC | 1516 to 1547 (+31) | +19 | 27 to 27 | -2 | -4 | about 162 MB |

Reading: without a collection, Event handles grow because UI Automation client objects release
their handles only when finalised. After one, the remainder is the same for 200 and 400 rebuilds,
so it is bounded (it follows the thread pool) rather than a leak. GDI objects never move.

## Lifecycle checklist (owner, phase 5)

To be run by the owner, because each needs a physical or system action. Expected result for every
row: the mirror on the AOC is present, flush against its clock, with live icons (not black), within
a few seconds, and `%TEMP%\traymirror.log` shows a rebuild.

| # | Action | Status |
|---|---|---|
| L1 | Restart Explorer (Task Manager, Windows Explorer, Restart) | pending |
| L2 | Unplug and replug the AOC, or Win+P "PC screen only" then "Extend" | pending |
| L3 | Make the AOC the main display, then the iiyama again | pending |
| L4 | Lock (Win+L) and unlock | pending |
| L5 | Sleep and wake | pending |
| L6 | Full-screen video on the AOC, then leave full screen (mirror hidden, then back with icons) | pending |
| L7 | Full-screen video on the iiyama (mirror stays visible) | checked: mirror stays visible |
| L8 | Taskbar auto-hide on, then off | pending |
| L9 | Light theme, then dark | pending |
| L10 | Transparency effects off, then on | pending |
| L11 | AOC scaling 125 %, then 100 % | pending |
| L12 | Second iiyama attached as a third monitor | pending (when attached) |

Simulated on the test machine, not yet real: posting `WM_WTSSESSION_CHANGE` (unlock) and
`WM_POWERBROADCAST` (resume) to the message window each rebuilt the mirror about 300 ms later; a
borderless window covering the AOC hid the mirror and, once closed, it came back with its icons; a
second launch of traymirror was answered by a rebuild in the running instance.
