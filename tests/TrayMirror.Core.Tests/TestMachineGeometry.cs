using TrayMirror.Core.Geometry;
using TrayMirror.Core.Input;

namespace TrayMirror.Core.Tests;

/// <summary>
/// The fork's test machine as measured on 2026-10-17 and recorded in docs/TEST-MATRIX.md: two
/// 1920x1080 monitors at 100%, the primary on the left.
/// </summary>
/// <remarks>
/// The relocation tests use these numbers, and the window rectangles they feed in are ones the
/// relocator actually logged on this machine, so a failure means a real popup would now be placed
/// differently, not merely that an invented case changed.
/// </remarks>
public static class TestMachineGeometry
{
    /// <summary>The primary monitor, the iiyama.</summary>
    public static PixelRect PrimaryMonitor => new(0, 0, 1920, 1080);

    /// <summary>The primary working area, above a 48 pixel taskbar.</summary>
    public static PixelRect PrimaryWorkArea => new(0, 0, 1920, 1032);

    /// <summary>The primary taskbar.</summary>
    public static PixelRect PrimaryTaskbar => new(0, 1032, 1920, 1080);

    /// <summary>The secondary monitor, the AOC, to the right of the primary.</summary>
    public static PixelRect SecondaryMonitor => new(1920, 0, 3840, 1080);

    /// <summary>The secondary working area.</summary>
    public static PixelRect SecondaryWorkArea => new(1920, 0, 3840, 1032);

    /// <summary>The strip from the overflow chevron at 1566 to the clock at 1834.</summary>
    public static TrayStrip Strip => TrayGeometry.Resolve(1566, 1834, PrimaryTaskbar);

    /// <summary>The mirror on the AOC, flush against its clock at 3762.</summary>
    public static PixelRect Mirror => new(3494, 1032, 3762, 1080);

    /// <summary>The distance from a primary tray x to the same point on the mirror.</summary>
    public const int MirrorOffset = 3494 - 1566;

    /// <summary>The tray buttons as <c>--probe</c> read them.</summary>
    public static IReadOnlyList<TrayIcon> Buttons =>
    [
        new(new PixelRect(1566, 1032, 1598, 1080), "SystemTray.NormalButton"),
        new(new PixelRect(1598, 1032, 1630, 1080), "SystemTray.NormalButton"),
        new(new PixelRect(1630, 1032, 1662, 1080), "SystemTray.NormalButton"),
        new(new PixelRect(1662, 1032, 1694, 1080), "SystemTray.NormalButton"),
        new(new PixelRect(1694, 1032, 1726, 1080), "SystemTray.NormalButton"),
        new(new PixelRect(1726, 1032, 1770, 1080), "SystemTray.NormalButton"),
        new(new PixelRect(1774, 1032, 1798, 1080), "SystemTray.AccentButton"),
        new(new PixelRect(1802, 1032, 1826, 1080), "SystemTray.OmniButtonRight"),
    ];

    /// <summary>The overflow chevron.</summary>
    public static PixelRect Chevron => new(1566, 1032, 1598, 1080);

    /// <summary>Steam.</summary>
    public static PixelRect Steam => new(1598, 1032, 1630, 1080);

    /// <summary>Discord.</summary>
    public static PixelRect Discord => new(1630, 1032, 1662, 1080);

    /// <summary>Windows Update.</summary>
    public static PixelRect WindowsUpdate => new(1662, 1032, 1694, 1080);

    /// <summary>The volume button.</summary>
    public static PixelRect Volume => new(1802, 1032, 1826, 1080);

    /// <summary>Moves a primary tray rectangle onto the mirror.</summary>
    /// <param name="primary">The rectangle on the primary taskbar.</param>
    /// <returns>The same rectangle on the mirror.</returns>
    public static PixelRect OnMirror(PixelRect primary)
    {
        return primary.Offset(MirrorOffset, 0);
    }
}
