using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Input;

/// <summary>
/// One button on the primary tray strip, as the boundary probe read it.
/// </summary>
/// <param name="Bounds">The button rectangle in physical screen pixels.</param>
/// <param name="ClassName">
/// The UI Automation class name, for example <c>SystemTray.NormalButton</c> for an application
/// icon. Unlike the element name, which is the tooltip text and is localised, the class name is the
/// same in every display language.
/// </param>
public sealed record TrayIcon(PixelRect Bounds, string ClassName)
{
    /// <summary>
    /// Gets a value indicating whether this button belongs to the quick-settings group: network,
    /// volume and, on a machine with one, battery.
    /// </summary>
    /// <remarks>
    /// Measured on build 26200: the network button is <c>SystemTray.AccentButton</c> and the
    /// volume button is <c>SystemTray.OmniButtonRight</c>. The clock and the notification button
    /// use the same <c>SystemTray.OmniButton</c> family, but both sit at or right of the clock,
    /// outside the strip, so a layout built for the strip never contains them.
    /// </remarks>
    public bool IsQuickSettings =>
        ClassName.StartsWith("SystemTray.AccentButton", StringComparison.Ordinal)
        || ClassName.StartsWith("SystemTray.OmniButton", StringComparison.Ordinal);
}
