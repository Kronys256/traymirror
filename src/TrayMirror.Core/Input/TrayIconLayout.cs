using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Input;

/// <summary>
/// The buttons on the primary tray strip, as the boundary probe last read them.
/// </summary>
/// <remarks>
/// <para>
/// Relocation needs to know which icon a click was for, not only where it landed: a popup is
/// anchored to its icon, and the wheel only means something over the quick-settings group. The
/// probe already reads every element's rectangle at each rebuild, so keeping them costs no UI
/// Automation call on the click path, where a cross-process round trip would delay the click.
/// </para>
/// <para>
/// Which icon lies under a point is rectangle arithmetic, the same kind of question as the
/// hit-test translation, so it lives here with tests rather than in the shell.
/// </para>
/// </remarks>
public sealed class TrayIconLayout
{
    /// <summary>
    /// The widest element still treated as an icon, as a multiple of the strip height.
    /// </summary>
    /// <remarks>
    /// Tray buttons measure 24 to 44 physical pixels on a 48 pixel taskbar. The panes that also
    /// fall inside the strip, such as <c>TrayNotifyWnd</c> at 354 pixels, are far wider.
    /// </remarks>
    private const int MaxIconWidthInHeights = 4;

    private readonly TrayIcon[] _icons;

    private TrayIconLayout(TrayIcon[] icons)
    {
        _icons = icons;
    }

    /// <summary>Gets a layout with no icons, used before the first successful probe.</summary>
    public static TrayIconLayout Empty { get; } = new([]);

    /// <summary>Gets the icons, ordered from left to right.</summary>
    public IReadOnlyList<TrayIcon> Icons => _icons;

    /// <summary>
    /// Builds a layout from the buttons the probe read, keeping those that belong to the strip.
    /// </summary>
    /// <param name="buttons">Every button element read from the primary taskbar.</param>
    /// <param name="strip">The resolved strip.</param>
    /// <returns>The layout.</returns>
    public static TrayIconLayout FromButtons(IEnumerable<TrayIcon> buttons, TrayStrip strip)
    {
        ArgumentNullException.ThrowIfNull(buttons);

        PixelRect area = strip.ScreenBounds;
        int maxWidth = Math.Max(strip.Height, 1) * MaxIconWidthInHeights;

        // One pixel of tolerance on each side: UI Automation reports rectangles in doubles that
        // the probe rounds, and the first and last buttons sit exactly on the strip's edges.
        TrayIcon[] icons = [.. buttons
            .Where(b => b is not null
                        && !b.Bounds.IsEmpty
                        && b.Bounds.Width <= maxWidth
                        && b.Bounds.Left >= area.Left - 1
                        && b.Bounds.Right <= area.Right + 1)
            .OrderBy(b => b.Bounds.Left)];

        return new TrayIconLayout(icons);
    }

    /// <summary>Finds the icon whose horizontal span contains a primary-screen x.</summary>
    /// <param name="x">The x coordinate on the primary screen.</param>
    /// <returns>The narrowest icon containing <paramref name="x"/>, or <see langword="null"/>.</returns>
    public TrayIcon? IconAt(int x)
    {
        TrayIcon? best = null;

        foreach (TrayIcon icon in _icons)
        {
            if (x >= icon.Bounds.Left
                && x < icon.Bounds.Right
                && (best is null || icon.Bounds.Width < best.Bounds.Width))
            {
                best = icon;
            }
        }

        return best;
    }

    /// <summary>
    /// Gets the rectangle of the icon under a primary-screen x, or a best guess when the layout
    /// has no icon there.
    /// </summary>
    /// <param name="strip">The resolved strip.</param>
    /// <param name="x">The x coordinate on the primary screen.</param>
    /// <returns>
    /// The icon rectangle. Without one (an icon added since the last probe, or a probe that read
    /// no buttons), a square as tall as the strip, centred on <paramref name="x"/> and kept inside
    /// the strip, which is what a tray icon is to within a few pixels.
    /// </returns>
    public PixelRect IconBoundsAt(TrayStrip strip, int x)
    {
        if (IconAt(x) is { } icon)
        {
            return icon.Bounds;
        }

        PixelRect area = strip.ScreenBounds;
        int side = Math.Min(Math.Max(strip.Height, 1), Math.Max(strip.Width, 1));
        int left = Math.Clamp(x - (side / 2), area.Left, Math.Max(area.Left, area.Right - side));

        return PixelRect.FromSize(left, area.Top, side, strip.Height);
    }
}
