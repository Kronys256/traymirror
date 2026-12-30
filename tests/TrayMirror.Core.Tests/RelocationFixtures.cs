using TrayMirror.Core.Geometry;
using TrayMirror.Core.Relocation;

namespace TrayMirror.Core.Tests;

/// <summary>
/// Clicks and windows for the relocation tests, taken from the test machine's log of 2026-10-17.
/// </summary>
public static class RelocationFixtures
{
    /// <summary>The style of a typical tray popup: <c>WS_POPUP</c>, no frame.</summary>
    public const long PopupStyle = WindowStyles.Popup;

    /// <summary>The style of a typical main window: a title bar and a sizing border.</summary>
    public const long MainStyle = WindowStyles.Caption | WindowStyles.ThickFrame;

    /// <summary>A click from the mirror on the AOC, on the given primary icon.</summary>
    /// <param name="primaryIcon">The icon on the primary taskbar.</param>
    /// <returns>The context the controller would arm the relocator with.</returns>
    public static RelocationContext ClickOn(PixelRect primaryIcon)
    {
        return new RelocationContext(
            @"\\.\DISPLAY1",
            TestMachineGeometry.PrimaryMonitor,
            TestMachineGeometry.PrimaryWorkArea,
            TestMachineGeometry.SecondaryMonitor,
            TestMachineGeometry.SecondaryWorkArea,
            primaryIcon,
            TestMachineGeometry.OnMirror(primaryIcon));
    }

    /// <summary>A visible, uncloaked, owned tool window: what most tray popups are.</summary>
    /// <param name="bounds">The window rectangle.</param>
    /// <param name="className">The window class.</param>
    /// <param name="window">The handle, used as an identity.</param>
    /// <param name="moved">Whether the reading came from a location change.</param>
    /// <returns>The candidate.</returns>
    public static PopupCandidate Popup(
        PixelRect bounds,
        string className = "SDL_app",
        nint window = 100,
        bool moved = false)
    {
        return new PopupCandidate(
            window,
            className,
            bounds,
            PopupStyle,
            WindowStyles.ToolWindow,
            HasOwner: true,
            IsOwnProcess: false,
            IsVisible: true,
            IsCloaked: false,
            moved ? PopupEvent.Moved : PopupEvent.Shown);
    }

    /// <summary>The quick-settings panel, created at the full working-area height.</summary>
    public static PixelRect QuickSettings => new(1536, 0, 1920, 1032);

    /// <summary>Steam's tray menu, opened at the cursor and overlapping the taskbar.</summary>
    public static PixelRect SteamMenu => new(1611, 600, 1819, 1056);

    /// <summary>Discord's tray menu, opened at the cursor and running off the bottom of the screen.</summary>
    public static PixelRect DiscordMenu => new(1616, 867, 1884, 1085);

    /// <summary>The Windows Update <c>#32768</c> menu, pushed against the right edge.</summary>
    public static PixelRect WindowsUpdateMenu => new(1628, 973, 1920, 1055);

    /// <summary>The overflow flyout, resting on the taskbar above the chevron.</summary>
    public static PixelRect OverflowFlyout => new(1465, 878, 1699, 1032);

    /// <summary>OneDrive's panel, 12 pixels above the taskbar, from the earlier attempt's log.</summary>
    public static PixelRect OneDrivePanel => new(1470, 380, 1830, 1020);
}
