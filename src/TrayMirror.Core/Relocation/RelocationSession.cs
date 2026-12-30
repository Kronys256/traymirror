using TrayMirror.Core.Geometry;

namespace TrayMirror.Core.Relocation;

/// <summary>The time limits and counts a <see cref="RelocationSession"/> works within.</summary>
/// <param name="ArmWindow">
/// How long after a mirror click a new window may still be taken as the popup that click opened.
/// </param>
/// <param name="HoldWhileOpen">
/// How long the session may stay armed past <paramref name="ArmWindow"/> while a window it moved is
/// still open, so that a submenu, or a popup opened from an icon inside the relocated overflow
/// flyout, follows its parent.
/// </param>
/// <param name="SnapBackWindow">
/// How long after a move the window is watched for moving itself back to the primary.
/// </param>
/// <param name="MaxCorrections">
/// How many times one window is put back before traymirror stops contesting it.
/// </param>
/// <param name="MaxWindows">How many windows one click may move.</param>
/// <param name="ImmediateSnapBack">
/// A return to exactly the rectangle the window was taken from, this soon after the move, means
/// its owner re-anchors it rather than merely repositioning it once.
/// </param>
/// <param name="MaxImmediateSnapBacks">
/// How many immediate returns are corrected before the window is treated as anchored and left alone.
/// </param>
public sealed record RelocationTimings(
    TimeSpan ArmWindow,
    TimeSpan HoldWhileOpen,
    TimeSpan SnapBackWindow,
    int MaxCorrections,
    int MaxWindows,
    TimeSpan ImmediateSnapBack,
    int MaxImmediateSnapBacks)
{
    /// <summary>Gets the limits traymirror uses.</summary>
    /// <remarks>
    /// <para>
    /// The 1.5 second arm window is the one the earlier relocator used. Measured on build 26200
    /// (docs/TEST-MATRIX.md): the slowest popup, the input language list, is placed about 900 ms
    /// after the click.
    /// </para>
    /// <para>
    /// A moved window is watched for as long as it is open, not for a fixed second. Measured on
    /// Steam: its menu moves itself back to the primary when it closes, 1.6 seconds after the
    /// click, and flashed there because a one-second watch had already ended. Three corrections
    /// still bound the whole exchange, so traymirror never ends up in a fight with a window that
    /// insists.
    /// </para>
    /// <para>
    /// One immediate return is corrected, because Steam's menu returns once 6 ms after being
    /// moved and then stays put. A second one means the owner re-anchors the window: measured on
    /// Explorer's XAML popups (the volume menu, the input language tooltip), which come back to
    /// the same rectangle 2 to 8 ms after every move. Contesting those only makes them flicker.
    /// </para>
    /// </remarks>
    public static RelocationTimings Default { get; } = new(
        TimeSpan.FromMilliseconds(1500),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(30),
        MaxCorrections: 3,
        MaxWindows: 8,
        TimeSpan.FromMilliseconds(50),
        MaxImmediateSnapBacks: 1);
}

/// <summary>What a <see cref="RelocationSession"/> asks the shell to do.</summary>
public enum RelocationStepKind
{
    /// <summary>Nothing is armed. The event is not worth looking at.</summary>
    Inactive = 0,

    /// <summary>Armed, but leave this window where it is.</summary>
    Ignore,

    /// <summary>Move this window to <see cref="RelocationStep.Target"/>.</summary>
    Move,
}

/// <summary>Why a <see cref="RelocationSession"/> gave the step it did, beyond the policy's verdict.</summary>
public enum SessionReason
{
    /// <summary>The policy decided; see <see cref="RelocationStep.Verdict"/>.</summary>
    Policy = 0,

    /// <summary>No click has armed the relocator.</summary>
    NotArmed,

    /// <summary>The arm window passed and nothing it moved is still open.</summary>
    Expired,

    /// <summary>The policy rejected this window earlier in the session.</summary>
    PreviouslyRejected,

    /// <summary>The click has already moved its limit of windows.</summary>
    WindowLimit,

    /// <summary>The window is where traymirror put it: the location change was traymirror's own move.</summary>
    OwnMove,

    /// <summary>The moved window stayed on the clicked monitor, inside its working area.</summary>
    StillInPlace,

    /// <summary>The moved window was hidden or cloaked, so it is no longer watched.</summary>
    Closed,

    /// <summary>The snap-back window passed, so the window is no longer contested.</summary>
    Settled,

    /// <summary>The window has been put back the maximum number of times.</summary>
    CorrectionLimit,

    /// <summary>
    /// The window returned at once to the rectangle it was taken from, again: its owner anchors
    /// it there, so moving it only makes it flicker.
    /// </summary>
    Anchored,
}

/// <summary>One decision from a <see cref="RelocationSession"/>.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Session">Why, at the session level.</param>
/// <param name="Verdict">The policy's verdict, when the policy was consulted.</param>
/// <param name="Target">Where to move the window, for <see cref="RelocationStepKind.Move"/>.</param>
/// <param name="Correction">
/// Zero for a first move; one or more when the window is being put back after moving itself.
/// </param>
public readonly record struct RelocationStep(
    RelocationStepKind Kind,
    SessionReason Session,
    PopupVerdict Verdict,
    PixelRect Target,
    int Correction);

/// <summary>
/// Tracks the windows one mirror click may move, from the click until the last of them closes.
/// </summary>
/// <remarks>
/// <para>
/// Armed by a click routed from a mirror, and only by that. A click on the real primary taskbar
/// never arms it, so nothing ever moves when the user uses the primary tray directly.
/// </para>
/// <para>
/// <strong>Every qualifying window, not only the first.</strong> The earlier relocator disarmed
/// after the first window it accepted, so a host or a transient window raised first used up the
/// click and the real popup stayed put. Here every window the policy accepts within the arm window
/// is moved, up to <see cref="RelocationTimings.MaxWindows"/>.
/// </para>
/// <para>
/// <strong>Snap-back.</strong> Some applications reposition a popup after it is shown, while it
/// animates in or after a DPI change. A moved window that returns to the primary within
/// <see cref="RelocationTimings.SnapBackWindow"/> is put back, at most
/// <see cref="RelocationTimings.MaxCorrections"/> times. A moved window that changes size on the
/// target, as one does when the target monitor's DPI differs, is pulled back inside the working
/// area.
/// </para>
/// <para>
/// Time is passed in rather than read, as <c>RebuildCoalescer</c> does, so the state machine is
/// tested without waiting. Single threaded: the shell calls it from the WinEvent callbacks, which
/// all arrive on the UI thread.
/// </para>
/// </remarks>
public sealed class RelocationSession
{
    private readonly RelocationTimings _timings;
    private readonly Dictionary<nint, Tracked> _moved = [];
    private readonly HashSet<nint> _rejected = [];

    private RelocationContext? _context;
    private DateTimeOffset _armedAt;

    /// <summary>Initialises a new instance of the <see cref="RelocationSession"/> class with the default limits.</summary>
    public RelocationSession()
        : this(RelocationTimings.Default)
    {
    }

    /// <summary>Initialises a new instance of the <see cref="RelocationSession"/> class.</summary>
    /// <param name="timings">The limits to work within.</param>
    public RelocationSession(RelocationTimings timings)
    {
        ArgumentNullException.ThrowIfNull(timings);
        _timings = timings;
    }

    /// <summary>Gets the click the session is armed with, or <see langword="null"/>.</summary>
    public RelocationContext? Context => _context;

    /// <summary>Gets the time at which the session was last armed.</summary>
    public DateTimeOffset ArmedAt => _armedAt;

    /// <summary>Gets the number of moved windows still being watched.</summary>
    public int OpenWindowCount => _moved.Count;

    /// <summary>
    /// Gets when the session ends if no event arrives first, or <see langword="null"/> when it is
    /// not armed. The shell sets a one-shot timer for it, to remove the hooks it installed for the
    /// session.
    /// </summary>
    public DateTimeOffset? EndsAt => _context is null
        ? null
        : _armedAt + (_moved.Count > 0 ? _timings.HoldWhileOpen : _timings.ArmWindow);

    /// <summary>Arms the session for a new click, forgetting everything from the previous one.</summary>
    /// <param name="context">The click.</param>
    /// <param name="now">The current time.</param>
    public void Arm(RelocationContext context, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        _armedAt = now;
        _moved.Clear();
        _rejected.Clear();
    }

    /// <summary>Ends the session.</summary>
    public void Disarm()
    {
        _context = null;
        _moved.Clear();
        _rejected.Clear();
    }

    /// <summary>Whether the session is armed at a given time.</summary>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> while events are worth looking at.</returns>
    public bool IsActive(DateTimeOffset now)
    {
        return EndsAt is { } end && now <= end;
    }

    /// <summary>Stops watching a moved window, because it was hidden or destroyed.</summary>
    /// <param name="window">The window.</param>
    /// <returns><see langword="true"/> when the window was being watched.</returns>
    public bool Forget(nint window)
    {
        return _moved.Remove(window);
    }

    /// <summary>Decides what to do about a window event.</summary>
    /// <param name="candidate">What the shell read about the window.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The step to take.</returns>
    public RelocationStep Observe(PopupCandidate candidate, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        if (_context is not { } context)
        {
            return Inactive(SessionReason.NotArmed);
        }

        if (!IsActive(now))
        {
            Disarm();
            return Inactive(SessionReason.Expired);
        }

        if (_rejected.Contains(candidate.Window))
        {
            return Ignore(SessionReason.PreviouslyRejected);
        }

        if (_moved.TryGetValue(candidate.Window, out Tracked tracked))
        {
            return ObserveMoved(candidate, tracked, context, now);
        }

        if (_moved.Count >= _timings.MaxWindows)
        {
            return Ignore(SessionReason.WindowLimit);
        }

        PopupVerdict verdict = PopupPolicy.Evaluate(candidate, context);
        switch (verdict.Kind)
        {
            case PopupVerdictKind.Relocate:
                PixelRect target = PopupAnchor.Place(candidate.Bounds, context);
                _moved[candidate.Window] = new Tracked(target, candidate.Bounds, 0, 0, now);
                return new RelocationStep(RelocationStepKind.Move, SessionReason.Policy, verdict, target, 0);

            case PopupVerdictKind.Reject:
                _ = _rejected.Add(candidate.Window);
                return new RelocationStep(RelocationStepKind.Ignore, SessionReason.Policy, verdict, PixelRect.Empty, 0);

            case PopupVerdictKind.Wait:
            default:
                return new RelocationStep(RelocationStepKind.Ignore, SessionReason.Policy, verdict, PixelRect.Empty, 0);
        }
    }

    private RelocationStep ObserveMoved(
        PopupCandidate candidate,
        Tracked tracked,
        RelocationContext context,
        DateTimeOffset now)
    {
        if (!candidate.IsVisible || candidate.IsCloaked)
        {
            _ = _moved.Remove(candidate.Window);
            return Ignore(SessionReason.Closed);
        }

        PixelRect bounds = candidate.Bounds;
        if (bounds == tracked.Placed)
        {
            return Ignore(SessionReason.OwnMove);
        }

        if (now - tracked.LastMovedAt > _timings.SnapBackWindow)
        {
            return Ignore(SessionReason.Settled);
        }

        int immediateSnaps = tracked.ImmediateSnaps;
        if (bounds == tracked.Source && now - tracked.LastMovedAt <= _timings.ImmediateSnapBack)
        {
            immediateSnaps++;
            if (immediateSnaps > _timings.MaxImmediateSnapBacks)
            {
                _ = _moved.Remove(candidate.Window);
                _ = _rejected.Add(candidate.Window);
                return Ignore(SessionReason.Anchored);
            }
        }

        if (tracked.Corrections >= _timings.MaxCorrections)
        {
            return Ignore(SessionReason.CorrectionLimit);
        }

        PixelRect target;
        if (PopupPolicy.IsMostlyInside(bounds, context.PrimaryMonitor))
        {
            // Back on the primary: the application put it where it first wanted it.
            target = PopupAnchor.Place(bounds, context);
        }
        else if (PopupPolicy.IsMostlyInside(bounds, context.TargetMonitor))
        {
            // Still on the target but changed, typically resized for the target's DPI. Keep it
            // inside the working area; if it already is, accept the application's adjustment.
            target = PopupAnchor.Clamp(bounds, context.TargetWorkArea);
            if (target == bounds)
            {
                _moved[candidate.Window] = tracked with { Placed = bounds };
                return Ignore(SessionReason.StillInPlace);
            }
        }
        else
        {
            return Ignore(SessionReason.Settled);
        }

        int correction = tracked.Corrections + 1;
        _moved[candidate.Window] = new Tracked(target, bounds, correction, immediateSnaps, now);
        return new RelocationStep(
            RelocationStepKind.Move,
            SessionReason.Policy,
            new PopupVerdict(PopupVerdictKind.Relocate, PopupReason.Accepted),
            target,
            correction);
    }

    private static RelocationStep Inactive(SessionReason reason)
    {
        return new RelocationStep(RelocationStepKind.Inactive, reason, default, PixelRect.Empty, 0);
    }

    private static RelocationStep Ignore(SessionReason reason)
    {
        return new RelocationStep(RelocationStepKind.Ignore, reason, default, PixelRect.Empty, 0);
    }

    /// <summary>A window this session moved.</summary>
    /// <param name="Placed">Where traymirror last put it.</param>
    /// <param name="Source">Where it was when traymirror last moved it.</param>
    /// <param name="Corrections">How many times it has been put back.</param>
    /// <param name="ImmediateSnaps">How many times it returned at once to <paramref name="Source"/>.</param>
    /// <param name="LastMovedAt">When traymirror last moved it.</param>
    private readonly record struct Tracked(
        PixelRect Placed,
        PixelRect Source,
        int Corrections,
        int ImmediateSnaps,
        DateTimeOffset LastMovedAt);
}
