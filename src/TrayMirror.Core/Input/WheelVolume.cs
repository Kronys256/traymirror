namespace TrayMirror.Core.Input;

/// <summary>
/// Turns a wheel movement over the mirrored quick-settings group into a new master volume.
/// </summary>
/// <remarks>
/// <para>
/// The wheel used to be replayed on the real volume icon with <c>SendInput</c>, which means moving
/// the cursor onto the primary taskbar for every notch. Measured on the test machine: the cursor
/// visibly jumped to the primary monitor and Windows' volume tooltip appeared there. The owner chose
/// to change the volume directly instead, through the documented Core Audio endpoint volume, with
/// no cursor movement. Windows' own volume tooltip does not appear at all on that route.
/// </para>
/// <para>
/// The arithmetic lives here so it is tested; the COM calls live in the shell.
/// </para>
/// </remarks>
public static class WheelVolume
{
    /// <summary>One wheel notch, <c>WHEEL_DELTA</c>.</summary>
    public const int WheelDelta = 120;

    /// <summary>The change per notch, on the 0 to 1 scale: two points, as the volume keys move it.</summary>
    public const float StepPerNotch = 0.02f;

    /// <summary>Computes the volume after a wheel movement.</summary>
    /// <param name="level">The current master volume, from 0 to 1.</param>
    /// <param name="wheelDelta">
    /// The wheel delta from <c>WM_MOUSEWHEEL</c>: positive away from the user, in multiples of
    /// <see cref="WheelDelta"/> per notch, or finer on a high-resolution wheel.
    /// </param>
    /// <returns>The new level, kept within 0 to 1.</returns>
    public static float Apply(float level, int wheelDelta)
    {
        // Proportional, not snapped to the two-point grid. A high-resolution wheel reports a notch
        // as several smaller deltas; snapping each of them would either swallow them or turn each
        // into a whole step.
        float next = level + (StepPerNotch * wheelDelta / WheelDelta);
        return Math.Clamp(next, 0f, 1f);
    }
}
