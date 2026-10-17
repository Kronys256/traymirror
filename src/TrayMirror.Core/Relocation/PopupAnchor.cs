using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Relocation;

/// <summary>
/// Works out where a popup goes on the clicked monitor, keeping the relationship to its icon that
/// the application chose on the primary.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Vertically</strong>, the popup keeps the gap it left above the primary working area
/// (0 pixels for quick settings, 12 for OneDrive, on build 26200) and gets the same gap above the
/// clicked monitor's working area. A menu opened at the cursor overlaps the taskbar on the primary;
/// it is given no gap rather than a negative one, so it rests on the target taskbar instead of
/// hiding behind it.
/// </para>
/// <para>
/// <strong>Horizontally</strong>, a popup flush with the primary working area's right edge, as
/// the quick-settings panel is, goes flush with the target's right edge. Any other popup keeps its
/// offset from the centre of the clicked icon, applied to the centre of the mirrored icon.
/// </para>
/// <para>
/// The result is always kept inside the target working area: never across two monitors and never
/// under the taskbar. Only the position changes. The size is the application's, so a popup larger
/// than the working area is aligned to its top-left corner and overflows to the right and bottom.
/// </para>
/// </remarks>
public static class PopupAnchor
{
    /// <summary>
    /// How close, in physical pixels, a popup's right edge must be to the primary working area's
    /// right edge to count as aligned to it.
    /// </summary>
    public const int RightEdgeSnap = 8;

    /// <summary>
    /// The largest gap above the working area that is carried across. Larger gaps are reduced to
    /// this, matching <see cref="PopupPolicy.VerticalReach"/>.
    /// </summary>
    public const int MaxKeptGap = PopupPolicy.VerticalReach;

    /// <summary>Computes the popup's rectangle on the clicked monitor.</summary>
    /// <param name="popup">The popup's rectangle on the primary monitor.</param>
    /// <param name="context">The click.</param>
    /// <returns>The rectangle to move the popup to, the same size as <paramref name="popup"/>.</returns>
    public static PixelRect Place(PixelRect popup, RelocationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        int width = popup.Width;
        int height = popup.Height;

        PixelRect source = context.PrimaryWorkArea;
        PixelRect target = context.TargetWorkArea;

        int gap = Math.Clamp(source.Bottom - popup.Bottom, 0, MaxKeptGap);
        int top = target.Bottom - gap - height;

        int left;
        if (Math.Abs(source.Right - popup.Right) <= RightEdgeSnap)
        {
            left = target.Right - (source.Right - popup.Right) - width;
        }
        else
        {
            int offset = popup.Left - CentreX(context.PrimaryIcon);
            left = CentreX(context.MirrorIcon) + offset;
        }

        return Clamp(PixelRect.FromSize(left, top, width, height), target);
    }

    /// <summary>
    /// Moves a rectangle the smallest distance that puts it inside an area, without resizing it.
    /// </summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="area">The area, typically a working area.</param>
    /// <returns>
    /// The moved rectangle. When it is wider or taller than the area, its left or top edge is
    /// aligned with the area's.
    /// </returns>
    public static PixelRect Clamp(PixelRect rect, PixelRect area)
    {
        if (area.IsEmpty)
        {
            return rect;
        }

        int left = Math.Clamp(rect.Left, area.Left, Math.Max(area.Left, area.Right - rect.Width));
        int top = Math.Clamp(rect.Top, area.Top, Math.Max(area.Top, area.Bottom - rect.Height));
        return PixelRect.FromSize(left, top, rect.Width, rect.Height);
    }

    private static int CentreX(PixelRect rect)
    {
        return rect.Left + (rect.Width / 2);
    }
}
