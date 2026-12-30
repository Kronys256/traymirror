using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Relocation;

/// <summary>Which WinEvent produced a <see cref="PopupCandidate"/>.</summary>
public enum PopupEvent
{
    /// <summary><c>EVENT_OBJECT_SHOW</c>: the window became visible.</summary>
    Shown = 0,

    /// <summary><c>EVENT_SYSTEM_MENUPOPUPSTART</c>: a Win32 <c>#32768</c> menu opened.</summary>
    MenuStarted,

    /// <summary><c>EVENT_OBJECT_UNCLOAKED</c>: a cloaked XAML window was revealed.</summary>
    Uncloaked,

    /// <summary><c>EVENT_OBJECT_LOCATIONCHANGE</c>: the window moved or changed size.</summary>
    Moved,
}

/// <summary>
/// What the shell read about a window that might be the popup a mirror click opened.
/// </summary>
/// <remarks>
/// A plain record so the decision about the window can be made, and tested, without Win32. The
/// shell fills it in from <c>GetWindowRect</c>, <c>GetWindowLongPtr</c>, <c>GetWindow</c> and
/// <c>DwmGetWindowAttribute</c> inside the WinEvent callback.
/// </remarks>
/// <param name="Window">The window handle, used only as an identity.</param>
/// <param name="ClassName">The window class, recorded in the log and used for measured exceptions.</param>
/// <param name="Bounds">The window rectangle in physical screen pixels.</param>
/// <param name="Style">The window style (<c>GWL_STYLE</c>).</param>
/// <param name="ExStyle">The extended window style (<c>GWL_EXSTYLE</c>).</param>
/// <param name="HasOwner">Whether the window has an owner window.</param>
/// <param name="IsOwnProcess">Whether the window belongs to traymirror itself.</param>
/// <param name="IsVisible">Whether the window is visible (<c>IsWindowVisible</c>).</param>
/// <param name="IsCloaked">Whether DWM reports the window as cloaked.</param>
/// <param name="Event">The event that produced this reading.</param>
public sealed record PopupCandidate(
    nint Window,
    string ClassName,
    PixelRect Bounds,
    long Style,
    long ExStyle,
    bool HasOwner,
    bool IsOwnProcess,
    bool IsVisible,
    bool IsCloaked,
    PopupEvent Event);

/// <summary>The window style bits the relocation rules read.</summary>
public static class WindowStyles
{
    /// <summary><c>WS_CHILD</c>.</summary>
    public const long Child = 0x40000000;

    /// <summary><c>WS_CAPTION</c>, which is <c>WS_BORDER | WS_DLGFRAME</c>: a title bar.</summary>
    public const long Caption = 0x00C00000;

    /// <summary><c>WS_THICKFRAME</c>: a sizing border.</summary>
    public const long ThickFrame = 0x00040000;

    /// <summary><c>WS_POPUP</c>.</summary>
    public const long Popup = 0x80000000;

    /// <summary><c>WS_EX_TOOLWINDOW</c>: never shown in the taskbar or in Alt+Tab.</summary>
    public const long ToolWindow = 0x00000080;

    /// <summary><c>WS_EX_APPWINDOW</c>: forced into the taskbar.</summary>
    public const long AppWindow = 0x00040000;
}
