using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Relocation;

/// <summary>
/// What a click on a mirror tells the relocator: which monitor the user is looking at, and which
/// icon they clicked, both on the primary taskbar and on the mirror.
/// </summary>
/// <remarks>
/// Every rectangle is in physical virtual-screen pixels, the units Win32 reports and
/// <c>SetWindowPos</c> takes, so nothing here depends on DPI. A context exists only because a
/// click was routed from a mirror: a click on the real primary taskbar never creates one, which is
/// what guarantees that nothing moves when the user uses the primary tray directly.
/// </remarks>
/// <param name="TargetDevice">The GDI device name of the monitor the user clicked on.</param>
/// <param name="PrimaryMonitor">The primary monitor's full bounds.</param>
/// <param name="PrimaryWorkArea">The primary monitor's working area.</param>
/// <param name="TargetMonitor">The clicked monitor's full bounds.</param>
/// <param name="TargetWorkArea">The clicked monitor's working area.</param>
/// <param name="PrimaryIcon">The clicked icon on the primary taskbar.</param>
/// <param name="MirrorIcon">The same icon on the mirror.</param>
public sealed record RelocationContext(
    string TargetDevice,
    PixelRect PrimaryMonitor,
    PixelRect PrimaryWorkArea,
    PixelRect TargetMonitor,
    PixelRect TargetWorkArea,
    PixelRect PrimaryIcon,
    PixelRect MirrorIcon);
