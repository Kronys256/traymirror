# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## Credits

- Lattice Labs: the repository scaffold, the design spec, and the CI and release workflows
  (`b7c219c`).
- Kronys: the three projects and everything listed below up to the gitWRLD999 entries
  (`d73964f`), written in an earlier fork that was later deleted.
- gitWRLD999: the v0.1.0 fixes (`a7f64ad` to `e354a9f`, upstream PR #6), which carried the code
  above forward after that fork was deleted.
- Dependabot: the GitHub Actions bumps from upstream PRs #1 to #5.

## [Unreleased]

### Added

- Initial repository scaffold: documentation, repository configuration (`global.json` SDK pin
  10.0.302, `Directory.Build.props` with strict Roslyn analyser settings, `.editorconfig`),
  CI and release workflows (`ci.yml`, `release.yml`), community health files, and MIT licence.
- `traymirror.sln` and the three projects: `TrayMirror` (WPF shell), `TrayMirror.Core` (WPF-free
  logic) and `TrayMirror.Core.Tests` (86 xUnit tests). This activates the `hashFiles` guards in
  `ci.yml`, so the `build` and `format` jobs now do real work.
- Phase 1, the mirror core. Tray boundaries are resolved from UI Automation, cropped relative to
  the `Shell_TrayWnd` origin, and composited onto each secondary monitor with
  `DwmRegisterThumbnail`, right aligned to that monitor's clock. Rebuilds are driven by the
  registered `TaskbarCreated` message, `WM_DISPLAYCHANGE`, `WM_DPICHANGED`, a working-area change,
  and a UI Automation structure-changed subscription on the tray. Nothing polls.
- Phase 2, input routing. A click on a mirror is translated to the matching primary-screen point by
  arithmetic in `TrayMirror.Core` and synthesised there with `SendInput`, and the flyout it opens is
  moved onto the mirror by `MenuRelocator` through two out-of-process `SetWinEventHook`
  registrations.
- `traymirror --probe`, which prints the monitor topology, both taskbar windows, the resolved
  boundaries and the full UI Automation element list of every taskbar. Boundary detection has to
  cope with a XAML tray that changes between Windows updates and differs by display language, so a
  bug report needs to say what the tray on that machine actually looks like.
- Configuration at `%APPDATA%\TrayMirror\traymirror.jsonc`, reloaded when the file changes, with
  per-monitor overrides, and a tray menu of exactly: Reload config, Start with Windows, Open config
  file, Open diagnostics log, Exit.

- Development scripts under `tools/`: `verify.ps1` (the full local gate), `check-prose.ps1` (the
  CI prose gate plus the house rules CI does not check), `screenshot.ps1` (one capture per monitor)
  and `resources.ps1` (handle, GDI and USER object counts). The application never calls them.

### Fixed

- A second click on a mirrored icon whose flyout was already open bounced the flyout to the primary
  monitor and back instead of closing it. The routed click reached the tray icon after the
  application had hidden the flyout on losing activation, so the icon handler read that as "not
  showing" and showed it again. traymirror now treats that click as a dismissal and hands the
  foreground back to the shell rather than routing anything.
- A mirror stayed on screen when an application went full screen and the shell hid the taskbar, then
  disappeared when the taskbar came back, which is exactly backwards. A hidden taskbar was being
  read as an absent one, which selected the corner-placement fallback meant for monitors that have
  no secondary taskbar at all. `ShellWatcher` now subscribes to taskbar show and hide events, and
  mirrors are hidden rather than destroyed, so they return with the taskbar.

### Changed

- Target framework back to `net10.0-windows10.0.22621.0` and `global.json` back to the 10.0.302
  pin with `latestFeature`, after gitWRLD999's commit `a7f64ad` had moved both to .NET 9. .NET 9
  support ends on 10 November 2026.
- NuGet lock files are committed again and the restore is locked in CI. Both shipped projects set
  `EnableSingleFileAnalyzer` and the build restores for `win-x64`, so the release workflow's
  single-file publish passes the locked restore.
- GitHub Actions: `checkout` 7, `setup-dotnet` 6, `cache` 6, `upload-artifact` 7,
  `download-artifact` 8 (Dependabot).
- From gitWRLD999's v0.1.0: the hidden-icons overflow flyout
  (`TopLevelWindowForOverflowXamlIsland`) is relocated onto the mirror, caught through
  `EVENT_OBJECT_UNCLOAKED` as well as `EVENT_OBJECT_SHOW` (`fb083f4`).
- From gitWRLD999's v0.1.0: the legacy `TrayNotifyWnd` left edge is a hard floor for the strip, so
  it cannot cross into pinned task buttons (`a13c406`).
- From gitWRLD999's v0.1.0: background threads and UI Automation workers attach to the default
  desktop, and unhandled exceptions are written to `%TEMP%\traymirror_crash.txt` (`e354a9f`).
- A left-click on a mirrored icon now activates the real tray icon through UI Automation's
  `InvokePattern` instead of warping the cursor and synthesising a click with `SendInput`. Measured
  on build 26200: every tray element exposes the pattern, invoking one opens its flyout, and the
  cursor does not move. `SendInput` stays as the fallback and as the only route for right clicks,
  middle clicks and the wheel.

### Fixed

- A second click on a mirrored icon whose flyout was already open bounced the flyout to the primary
  monitor and back instead of closing it. Two causes, both now addressed: the routed click reached
  the tray icon after the application had hidden the flyout on losing activation, so the icon
  handler read that as "not showing" and showed it again; and a synthesised click took the
  foreground in the first place. Invoking takes no foreground, and a second click on an open flyout
  is now treated as a dismissal rather than routed. Verified end to end on kDrive: open, relocate to
  the secondary monitor, close, with the cursor unmoved throughout.

- A mirror stayed on screen while an application ran full screen, and the mirror is topmost, so
  the strip floated over the full-screen application. Detection was the missing piece and the
  previous attempt was built on a false premise: measured on build 26200, the shell does not hide
  the taskbar for a full-screen application, it leaves the window visible at the same rectangle and
  lets it be covered, so no visibility event is ever raised. `FullScreenWatcher` now watches the
  windows themselves, per monitor, comparing against monitor bounds rather than the working area so
  that maximised windows are not mistaken for full-screen ones.

- The quick-settings panel behind the Volume and Network icons opened on the primary monitor
  rather than on the mirror. Two separate causes: the shape rule that keeps host windows out also
  excluded it, because it really is created at the full height of the screen; and opening it also
  creates a 0x0 popup that was being accepted as the flyout, relocating nothing while consuming the
  arming so the real panel never moved. An empty rectangle is now rejected before the window class
  is considered.

- A failed tray boundary read hid the mirrors and then left them hidden. Hiding rather than
  tearing down was already the right response, but recovery was left to the next shell event, and
  observed on build 26200 there may not be one: a single failed read left the mirrors hidden with
  the desktop otherwise idle. A failed read is now retried up to five times, one second apart, and
  gives up in favour of waiting for a shell event after that.

- From gitWRLD999's v0.1.0: Explorer's transparent backdrop and dismissal surfaces, raised when a
  shell flyout opens, were taken for full-screen applications and hid the mirrors.
  `FullScreenWatcher` now ignores them (`4fe861f`).
- From gitWRLD999's v0.1.0: a dismissed XAML flyout is cloaked rather than hidden, so it still
  read as open and the next click was treated as a dismissal. The open check now reads
  `DWMWA_CLOAKED` (`3d7b477`).

### Known limits

- Explorer's own XAML popups cannot be moved: the volume icon's context menu and the input
  language tooltip stay on the primary monitor. Measured on build 26200, Explorer puts them back at
  their anchor on the real taskbar 2 to 8 ms after every move. traymirror corrects one return and
  then leaves them alone, so they do not flicker between monitors.
- With a full-screen application on the primary monitor, opening quick settings from a mirror
  brings the primary taskbar up over the application, and it stays there after the panel closes
  until you click back into the application or any other window. Windows refuses to let traymirror
  hand the foreground back while the panel is open.
- With a full-screen application covering the primary taskbar, right and middle clicks on a mirror
  are not passed on, because they would land on the application instead of the tray icon. Left
  clicks and the wheel still work.
- Windows' own volume tooltip does not appear when the wheel is turned over a mirror, because the
  volume is changed directly rather than through the real icon.
- The mirrored strip does not take the taskbar's tint while transparency effects are on. A DWM
  thumbnail carries the source window's own surface, and the tint comes from an acrylic backdrop
  drawn behind the taskbar during composition. Turning transparency effects off makes both bars a
  flat colour that the mirror matches exactly.

---

[Unreleased]: https://github.com/latticelabs-au/traymirror/commits/HEAD
