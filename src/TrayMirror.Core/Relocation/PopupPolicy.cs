using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Relocation;

/// <summary>What <see cref="PopupPolicy"/> decided about a window.</summary>
public enum PopupVerdictKind
{
    /// <summary>Move it to the clicked monitor.</summary>
    Relocate = 0,

    /// <summary>
    /// Not now, but look again if it moves, resizes or reappears: it may not be in place yet.
    /// </summary>
    Wait,

    /// <summary>Never move this window, whatever it does next.</summary>
    Reject,
}

/// <summary>Why <see cref="PopupPolicy"/> decided what it did. Recorded in the log.</summary>
public enum PopupReason
{
    /// <summary>It is a popup near the clicked icon, on the primary monitor.</summary>
    Accepted = 0,

    /// <summary>It belongs to traymirror.</summary>
    OwnProcess,

    /// <summary>It is a child window; its top-level window is what moves.</summary>
    ChildWindow,

    /// <summary>It has a frame and a taskbar button: an application's main window.</summary>
    MainWindow,

    /// <summary>It is not visible.</summary>
    NotVisible,

    /// <summary>DWM has it cloaked, so nothing of it is on screen.</summary>
    Cloaked,

    /// <summary>It has no size yet. Measured: XAML popups are shown at 0x0 and sized afterwards.</summary>
    NotSizedYet,

    /// <summary>It covers half the primary monitor or more: a host or an overlay, not a popup.</summary>
    HostSized,

    /// <summary>It is already on the clicked monitor.</summary>
    AlreadyOnTarget,

    /// <summary>It is not on the primary monitor, typically parked off screen until it is placed.</summary>
    OffScreen,

    /// <summary>It is on the primary monitor, but nowhere near the clicked icon.</summary>
    FarFromIcon,
}

/// <summary>The decision about one window and the rule behind it.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Reason">Why.</param>
public readonly record struct PopupVerdict(PopupVerdictKind Kind, PopupReason Reason);

/// <summary>
/// Decides whether a window that appeared after a mirror click is the popup that click opened.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Generic rules, not a list of applications.</strong> The rules describe what a tray
/// popup looks like rather than which classes produce one, because every toolkit uses its own
/// class names and an allow list fails on the first application nobody measured. That was the
/// measured failure of the earlier relocator: Steam's and Discord's menus, the volume menu and the
/// input language list all stayed on the primary monitor (docs/TEST-MATRIX.md).
/// </para>
/// <para>
/// A tray popup is a top-level window with no title bar and no taskbar button, smaller than half
/// the screen, that appears on the primary monitor next to the icon that was clicked. Each part of
/// that sentence is one rule below, and each rule has a named constant and a test.
/// </para>
/// <para>
/// <strong>Wait is not reject.</strong> A window that is not yet where it will end up (shown at
/// 0x0, parked off screen at 32767, or still being placed) is looked at again when it moves.
/// Judging a window only at the instant it is shown is what made the earlier relocator miss them.
/// </para>
/// </remarks>
public static class PopupPolicy
{
    /// <summary>
    /// How far, in physical pixels, a popup may sit sideways from the clicked icon.
    /// </summary>
    /// <remarks>
    /// A tray popup is anchored to its icon: centred on it, aligned to one of its edges, opened at
    /// the cursor over it, or aligned to the screen edge beside it, and in every measured case its
    /// horizontal span contains or touches the icon. The margin covers a menu that opens just past
    /// the cursor. A 26 pixel high Chromium window at x=45, a long way from the tray, was moved by
    /// mistake by the earlier relocator for want of this rule.
    /// </remarks>
    public const int HorizontalReach = 64;

    /// <summary>
    /// How far above the primary working area's bottom edge a popup's bottom edge may be.
    /// </summary>
    /// <remarks>
    /// Popups rest on the taskbar or a little above it: 0 pixels for quick settings and kDrive and
    /// 12 for OneDrive, on build 26200. Menus opened at the cursor overlap the taskbar instead,
    /// which this allows. 320 pixels is generous on purpose, because a popup that stays on the wrong
    /// monitor is a worse failure than a window near the tray that moves with it.
    /// </remarks>
    public const int VerticalReach = 320;

    /// <summary>
    /// The share of the primary monitor, in percent, from which a window counts as a host or an
    /// overlay rather than a popup.
    /// </summary>
    /// <remarks>
    /// Measured on build 26200: the input switcher raises a 3840x1080 dismiss overlay and a
    /// 1920x1080 host before its list, and moving either moves nothing visible while leaving an
    /// invisible window over the target monitor. The quick-settings panel, the tallest real popup,
    /// is 384x1032, about a fifth of the screen.
    /// </remarks>
    public const int HostAreaPercent = 50;

    /// <summary>
    /// Shell flyout classes measured on build 26200 to be the window that carries the pixels.
    /// </summary>
    /// <remarks>
    /// They are exempt from the main-window rule only, as a precaution: the shell does not always
    /// mark its own windows the way an application would, and each of these was relocated
    /// successfully before this policy existed. Every other rule still applies to them.
    /// </remarks>
    private static readonly string[] _measuredShellFlyouts =
    [
        "#32768",
        "ControlCenterWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "Xaml_WindowedPopupClass",
        "XamlExplorerHostIslandWindow",
    ];

    /// <summary>Decides what to do with a window.</summary>
    /// <param name="candidate">What the shell read about the window.</param>
    /// <param name="context">The click that armed the relocator.</param>
    /// <returns>The verdict and the rule behind it.</returns>
    public static PopupVerdict Evaluate(PopupCandidate candidate, RelocationContext context)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(context);

        if (candidate.IsOwnProcess)
        {
            return Reject(PopupReason.OwnProcess);
        }

        if ((candidate.Style & WindowStyles.Child) != 0)
        {
            return Reject(PopupReason.ChildWindow);
        }

        if (!candidate.IsVisible)
        {
            return Wait(PopupReason.NotVisible);
        }

        if (candidate.IsCloaked)
        {
            return Wait(PopupReason.Cloaked);
        }

        PixelRect bounds = candidate.Bounds;
        if (bounds.IsEmpty)
        {
            return Wait(PopupReason.NotSizedYet);
        }

        if (IsMainWindow(candidate) && !IsMeasuredShellFlyout(candidate.ClassName))
        {
            return Reject(PopupReason.MainWindow);
        }

        if (IsHostSized(bounds, context.PrimaryMonitor))
        {
            return Wait(PopupReason.HostSized);
        }

        if (IsMostlyInside(bounds, context.TargetMonitor))
        {
            return Wait(PopupReason.AlreadyOnTarget);
        }

        if (!IsMostlyInside(bounds, context.PrimaryMonitor))
        {
            return Wait(PopupReason.OffScreen);
        }

        if (!IsNearIcon(bounds, context))
        {
            return Wait(PopupReason.FarFromIcon);
        }

        return new PopupVerdict(PopupVerdictKind.Relocate, PopupReason.Accepted);
    }

    /// <summary>
    /// Whether a window looks like an application's main window: it has a frame, and Windows gives
    /// it a taskbar button.
    /// </summary>
    /// <param name="candidate">The window.</param>
    /// <returns><see langword="true"/> for a main window.</returns>
    /// <remarks>
    /// The taskbar half is the documented rule for which windows get a button: an unowned window
    /// without <c>WS_EX_TOOLWINDOW</c>, or any window with <c>WS_EX_APPWINDOW</c>. A tray popup
    /// never wants a button. The frame half stops a frameless popup that merely forgot to opt out
    /// of the taskbar from being taken for a main window. Main windows, such as Steam's library or
    /// Discord's chat opened from their icons, are out of scope by the owner's decision.
    /// </remarks>
    internal static bool IsMainWindow(PopupCandidate candidate)
    {
        bool hasTaskbarButton = (candidate.ExStyle & WindowStyles.AppWindow) != 0
                                || (!candidate.HasOwner && (candidate.ExStyle & WindowStyles.ToolWindow) == 0);

        bool hasFrame = (candidate.Style & WindowStyles.Caption) == WindowStyles.Caption
                        || (candidate.Style & WindowStyles.ThickFrame) != 0;

        return hasTaskbarButton && hasFrame;
    }

    /// <summary>Whether a window covers at least <see cref="HostAreaPercent"/> of the monitor.</summary>
    /// <param name="bounds">The window rectangle.</param>
    /// <param name="monitor">The primary monitor.</param>
    /// <returns><see langword="true"/> for a host-sized window.</returns>
    internal static bool IsHostSized(PixelRect bounds, PixelRect monitor)
    {
        if (monitor.IsEmpty)
        {
            return false;
        }

        long window = (long)bounds.Width * bounds.Height;
        long screen = (long)monitor.Width * monitor.Height;
        return window * 100 >= screen * HostAreaPercent;
    }

    /// <summary>Whether more than half of a rectangle lies inside an area.</summary>
    /// <param name="bounds">The rectangle.</param>
    /// <param name="area">The area, typically a monitor.</param>
    /// <returns><see langword="true"/> when most of <paramref name="bounds"/> is inside.</returns>
    internal static bool IsMostlyInside(PixelRect bounds, PixelRect area)
    {
        if (bounds.IsEmpty || area.IsEmpty)
        {
            return false;
        }

        PixelRect overlap = bounds.Intersect(area);
        long inside = (long)overlap.Width * overlap.Height;
        long total = (long)bounds.Width * bounds.Height;
        return inside * 2 > total;
    }

    /// <summary>Whether a rectangle sits where a popup for the clicked icon would.</summary>
    /// <param name="bounds">The window rectangle.</param>
    /// <param name="context">The click.</param>
    /// <returns><see langword="true"/> when it is beside the icon and low on the screen.</returns>
    internal static bool IsNearIcon(PixelRect bounds, RelocationContext context)
    {
        PixelRect icon = context.PrimaryIcon;
        int sideways = Math.Max(0, Math.Max(icon.Left - bounds.Right, bounds.Left - icon.Right));
        if (sideways > HorizontalReach)
        {
            return false;
        }

        return bounds.Bottom >= context.PrimaryWorkArea.Bottom - VerticalReach
               && bounds.Top < context.PrimaryMonitor.Bottom;
    }

    private static bool IsMeasuredShellFlyout(string className)
    {
        return _measuredShellFlyouts.Contains(className, StringComparer.Ordinal);
    }

    private static PopupVerdict Wait(PopupReason reason)
    {
        return new PopupVerdict(PopupVerdictKind.Wait, reason);
    }

    private static PopupVerdict Reject(PopupReason reason)
    {
        return new PopupVerdict(PopupVerdictKind.Reject, reason);
    }
}
