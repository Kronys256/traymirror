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
