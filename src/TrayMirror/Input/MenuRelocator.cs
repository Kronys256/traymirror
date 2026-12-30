using System.Diagnostics;
using System.Globalization;
using System.Windows.Threading;
using TrayMirror.Core.Diagnostics;
using TrayMirror.Core.Geometry;
using TrayMirror.Core.Relocation;
using TrayMirror.Interop;

namespace TrayMirror.Input;

/// <summary>
/// Moves the popups that a click routed from a mirror opens on the primary monitor across to the
/// monitor the user actually clicked on.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Why this is needed at all.</strong> A routed click reaches the real tray icon on the
/// primary taskbar, so an application that places its popup from the icon's rectangle opens it on
/// the primary. Without injecting into anything, the only remedy is to see that window appear and
/// move it.
/// </para>
/// <para>
/// <strong>Hooks.</strong> Three permanent, global, out-of-process <c>SetWinEventHook</c>
/// registrations: <c>EVENT_SYSTEM_MENUPOPUPSTART</c> catches classic Win32 <c>#32768</c> tray
/// menus; <c>EVENT_OBJECT_SHOW</c> catches XAML island flyouts such as the quick-settings panels,
/// which never raise the menu event, and the popups of every other toolkit; and
/// <c>EVENT_OBJECT_UNCLOAKED</c> catches the overflow flyout, which is revealed rather than shown
/// when it reopens. While a click is being followed, four more are installed and removed again:
/// <c>EVENT_OBJECT_LOCATIONCHANGE</c>, for popups shown first and placed afterwards and for windows
/// that move themselves back, and <c>EVENT_OBJECT_HIDE</c>, <c>EVENT_OBJECT_DESTROY</c> and
/// <c>EVENT_OBJECT_CLOAKED</c>, which say when a moved window has closed. Every one is registered
/// out of process, so nothing is loaded into Explorer or into any other process.
/// </para>
/// <para>
/// <strong>Deciding</strong> belongs to <see cref="RelocationSession"/>, <see cref="PopupPolicy"/>
/// and <see cref="PopupAnchor"/> in <c>TrayMirror.Core</c>, where it is tested. This class reads
/// windows, moves them, and records what it did.
/// </para>
/// <para>
/// <strong>Moving</strong> happens inside the WinEvent callback, so a popup spends as little time
/// as possible on the wrong monitor. It is a position change only:
/// <c>SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER</c>. The foreground is never
/// touched, because several tray popups, quick settings among them, close the moment they lose it.
/// The one exception is the overflow flyout; see <see cref="Move"/>.
/// </para>
/// <para>All members run on the UI thread, which is where the hook callbacks are delivered.</para>
/// </remarks>
internal sealed class MenuRelocator : IDisposable
{
    /// <summary>
    /// The overflow flyout, which gitWRLD999 measured as needing a z-order change when moved.
    /// </summary>
    private const string OverflowFlyoutClass = "TopLevelWindowForOverflowXamlIsland";

    /// <summary>Slack added to the session's end time before the timer checks it.</summary>
    private static readonly TimeSpan _endTimerSlack = TimeSpan.FromMilliseconds(50);

    private readonly IDiagnosticsSink _log;
    private readonly Dispatcher _dispatcher;
    private readonly NativeMethods.WinEventProc _callback;
    private readonly int _ownProcessId;
    private readonly RelocationSession _session = new();
    private readonly List<nint> _permanentHooks = [];
    private readonly List<nint> _sessionHooks = [];
    private readonly Dictionary<int, string> _processNames = [];
    private readonly HashSet<(nint Window, string Reason)> _loggedIgnores = [];
    private readonly Stopwatch _sinceClick = new();

    private DispatcherTimer? _endTimer;
    private int _movedCount;
    private bool _reportedFirstMove;
    private bool _disposed;

    /// <summary>
    /// Initialises a new instance of the <see cref="MenuRelocator"/> class and registers the
    /// permanent hooks.
    /// </summary>
    /// <param name="log">Where to record what was relocated and what was not.</param>
    /// <param name="dispatcher">The UI thread's dispatcher, for the timer that ends a session.</param>
    /// <remarks>
    /// Must be constructed on the UI thread, because that is the thread the hook events are
    /// delivered to.
    /// </remarks>
    internal MenuRelocator(IDiagnosticsSink log, Dispatcher dispatcher)
    {
        _log = log;
        _dispatcher = dispatcher;
        _callback = OnWinEvent;
        _ownProcessId = Environment.ProcessId;

        foreach (int eventId in new[]
                 {
                     NativeMethods.EventSystemMenuPopupStart,
                     NativeMethods.EventObjectShow,
                     NativeMethods.EventObjectUncloaked,
                 })
        {
            nint hook = Hook(eventId);
            if (hook == 0)
            {
                _log.Write("menu", "A WinEvent hook could not be registered. Some popups will stay on the primary monitor.");
                continue;
            }

            _permanentHooks.Add(hook);
        }
    }

    /// <summary>Raised the first time a click's popup is moved onto the clicked monitor.</summary>
    internal event EventHandler<FlyoutRelocatedEventArgs>? FlyoutRelocated;

    /// <summary>
    /// Starts following a click routed from a mirror. Anything still followed from an earlier
    /// click is forgotten.
    /// </summary>
    /// <param name="context">The clicked monitor and icon.</param>
    internal void Arm(RelocationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_disposed)
        {
            return;
        }

        _session.Arm(context, DateTimeOffset.UtcNow);
        _sinceClick.Restart();
        _loggedIgnores.Clear();
        _processNames.Clear();
        _movedCount = 0;
        _reportedFirstMove = false;

        InstallSessionHooks();
        ScheduleEnd();
    }

    /// <summary>Stops following the current click.</summary>
    internal void Disarm()
    {
        EndSession(logSummary: false);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        EndSession(logSummary: false);

        foreach (nint hook in _permanentHooks)
        {
            _ = NativeMethods.UnhookWinEvent(hook);
        }

        _permanentHooks.Clear();
        GC.KeepAlive(_callback);
    }

    private static PopupEvent ToPopupEvent(int eventId)
    {
        return eventId switch
        {
            NativeMethods.EventSystemMenuPopupStart => PopupEvent.MenuStarted,
            NativeMethods.EventObjectUncloaked => PopupEvent.Uncloaked,
            NativeMethods.EventObjectLocationChange => PopupEvent.Moved,
            _ => PopupEvent.Shown,
        };
    }

    private static int CentreX(PixelRect rect)
    {
        return rect.Left + (rect.Width / 2);
    }

    private nint Hook(int eventId)
    {
        return NativeMethods.SetWinEventHook(
            eventId,
            eventId,
            0,
            _callback,
            0,
            0,
            NativeMethods.WineventOutOfContext | NativeMethods.WineventSkipOwnProcess);
    }

    private void InstallSessionHooks()
    {
        if (_sessionHooks.Count > 0)
        {
            return;
        }

        foreach (int eventId in new[]
                 {
                     NativeMethods.EventObjectLocationChange,
                     NativeMethods.EventObjectHide,
                     NativeMethods.EventObjectDestroy,
                     NativeMethods.EventObjectCloaked,
                 })
        {
            nint hook = Hook(eventId);
            if (hook != 0)
            {
                _sessionHooks.Add(hook);
            }
        }
    }

    private void RemoveSessionHooks()
    {
        foreach (nint hook in _sessionHooks)
        {
            _ = NativeMethods.UnhookWinEvent(hook);
        }

        _sessionHooks.Clear();
    }

    /// <summary>
    /// Sets a one-shot timer for the moment the session would end with no further events, so the
    /// session hooks never outlive it. Rescheduled whenever that moment moves. A bounded timer for
    /// a known deadline, not a poll.
    /// </summary>
    private void ScheduleEnd()
    {
        if (_session.EndsAt is not { } end)
        {
            return;
        }

        if (_endTimer is null)
        {
            _endTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher);
            _endTimer.Tick += OnEndTimer;
        }

        TimeSpan due = end - DateTimeOffset.UtcNow + _endTimerSlack;
        _endTimer.Stop();
        _endTimer.Interval = due > TimeSpan.Zero ? due : _endTimerSlack;
        _endTimer.Start();
    }

    private void OnEndTimer(object? sender, EventArgs e)
    {
        _endTimer?.Stop();

        if (_session.IsActive(DateTimeOffset.UtcNow))
        {
            ScheduleEnd();
            return;
        }

        EndSession(logSummary: true);
    }

    private void EndSession(bool logSummary)
    {
        _endTimer?.Stop();

        if (_sessionHooks.Count == 0 && _session.Context is null)
        {
            return;
        }

        if (logSummary && _log.IsEnabled)
        {
            _log.Write("menu", string.Create(
                CultureInfo.InvariantCulture,
                $"Relocation session ended {_sinceClick.ElapsedMilliseconds} ms after the click: {_movedCount} move(s)."));
        }

        _session.Disarm();
        RemoveSessionHooks();
    }

    private void OnWinEvent(
        nint hook,
        int eventId,
        nint window,
        int objectId,
        int childId,
        int threadId,
        int timestamp)
    {
        if (window == 0 || _disposed || _session.Context is null)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!_session.IsActive(now))
        {
            // Not from inside the callback: let it return first, then unhook.
            _ = _dispatcher.BeginInvoke(() => EndSession(logSummary: true), DispatcherPriority.Background);
            return;
        }

        switch (eventId)
        {
            case NativeMethods.EventObjectHide:
            case NativeMethods.EventObjectDestroy:
            case NativeMethods.EventObjectCloaked:
                if (objectId == NativeMethods.ObjidWindow && childId == 0 && _session.Forget(window))
                {
                    ScheduleEnd();
                }

                return;

            case NativeMethods.EventSystemMenuPopupStart:
                // Measured on build 26200: this event arrives with idObject -4 (OBJID_CLIENT) and
                // idChild -45, so it must not get the OBJID_WINDOW filter below. The earlier
                // relocator applied it, and this hook never delivered a single menu.
                break;

            default:
                // Show, uncloak and location changes also arrive for parts of windows (the caret,
                // the cursor, and the InputSite children of XAML islands with positive object ids).
                if (objectId != NativeMethods.ObjidWindow || childId != 0)
                {
                    return;
                }

                break;
        }

        long style = NativeMethods.GetWindowStyle(window, NativeMethods.GwlStyle);
        if ((style & WindowStyles.Child) != 0)
        {
            // A child moves with its top-level window. Dropped before anything else is read,
            // because location changes for children are by far the most frequent event here.
            return;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out int processId);

        var candidate = new PopupCandidate(
            window,
            NativeMethods.GetWindowClassName(window),
            NativeMethods.GetWindowBounds(window),
            style,
            NativeMethods.GetWindowStyle(window, NativeMethods.GwlExStyle),
            NativeMethods.GetWindow(window, NativeMethods.GwOwner) != 0,
            processId == _ownProcessId,
            NativeMethods.IsWindowVisible(window),
            IsCloaked(window),
            ToPopupEvent(eventId));

        RelocationStep step = _session.Observe(candidate, now);

        switch (step.Kind)
        {
            case RelocationStepKind.Move:
                Move(candidate, step, processId);
                break;

            case RelocationStepKind.Ignore:
                LogIgnored(candidate, step, processId);
                break;

            case RelocationStepKind.Inactive:
            default:
                break;
        }
    }

    /// <summary>Moves a window and records the move.</summary>
    /// <param name="candidate">The window as read.</param>
    /// <param name="step">The session's decision.</param>
    /// <param name="processId">The window's process.</param>
    /// <remarks>
    /// The overflow flyout keeps the treatment gitWRLD999 gave it in <c>fb083f4</c>,
    /// <c>HWND_TOPMOST</c> with <c>SWP_SHOWWINDOW</c>, which that commit records as needed to keep
    /// its DirectComposition content rendering after the move. Every other window keeps its
    /// z-order: the earlier relocator made every moved window permanently topmost.
    /// </remarks>
    private void Move(PopupCandidate candidate, RelocationStep step, int processId)
    {
        bool overflow = string.Equals(candidate.ClassName, OverflowFlyoutClass, StringComparison.Ordinal);

        int flags = NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate | NativeMethods.SwpNoOwnerZOrder
                    | (overflow ? NativeMethods.SwpShowWindow : NativeMethods.SwpNoZOrder);

        bool moved = NativeMethods.SetWindowPos(
            candidate.Window,
            overflow ? NativeMethods.HwndTopmost : 0,
            step.Target.Left,
            step.Target.Top,
            0,
            0,
            flags);

        int error = moved ? 0 : System.Runtime.InteropServices.Marshal.GetLastWin32Error();

        if (moved)
        {
            _movedCount++;
        }

        string correction = step.Correction > 0
            ? string.Create(CultureInfo.InvariantCulture, $", correction {step.Correction}")
            : string.Empty;

        _log.Write("menu", string.Create(
            CultureInfo.InvariantCulture,
            $"{(moved ? "Relocated" : "Failed to relocate")} a {candidate.ClassName} (pid {processId} {ProcessName(processId)}, {candidate.Event}) from {candidate.Bounds} to {step.Target}, {_sinceClick.ElapsedMilliseconds} ms after the click{correction}{(moved ? string.Empty : string.Create(CultureInfo.InvariantCulture, $", Win32 error {error}"))}."));

        ScheduleEnd();

        if (moved && step.Correction == 0 && !_reportedFirstMove && _session.Context is { } context)
        {
            _reportedFirstMove = true;
            FlyoutRelocated?.Invoke(this, new FlyoutRelocatedEventArgs(candidate.Window, CentreX(context.PrimaryIcon)));
        }
    }

    /// <summary>
    /// Records a window the session left alone, once per window and reason per click.
    /// </summary>
    /// <remarks>
    /// Recorded rather than dropped. The windows tray applications use for popups are not
    /// documented and change between updates, so the log has to say what was offered and why it
    /// was not taken before anyone can judge whether it should have been. traymirror's own moves
    /// and repeated rejections are left out, because they say nothing new.
    /// </remarks>
    private void LogIgnored(PopupCandidate candidate, RelocationStep step, int processId)
    {
        if (!_log.IsEnabled
            || step.Session is SessionReason.OwnMove or SessionReason.PreviouslyRejected)
        {
            return;
        }

        string reason = step.Session == SessionReason.Policy
            ? step.Verdict.Reason.ToString()
            : step.Session.ToString();

        if (!_loggedIgnores.Add((candidate.Window, reason)))
        {
            return;
        }

        _log.Write("menu", string.Create(
            CultureInfo.InvariantCulture,
            $"Left a {candidate.ClassName} (pid {processId} {ProcessName(processId)}, {candidate.Event}) at {candidate.Bounds} alone, {_sinceClick.ElapsedMilliseconds} ms after the click: {reason}. Style 0x{candidate.Style:X8}, ex 0x{candidate.ExStyle:X8}, owner {(candidate.HasOwner ? "yes" : "no")}."));
    }

    private static bool IsCloaked(nint window)
    {
        int hr = DwmApi.DwmGetWindowAttribute(window, DwmApi.DwmwaCloaked, out int cloaked, sizeof(int));
        return hr >= 0 && cloaked != 0;
    }

    private string ProcessName(int processId)
    {
        if (_processNames.TryGetValue(processId, out string? cached))
        {
            return cached;
        }

        string name;
        try
        {
            using var process = Process.GetProcessById(processId);
            name = process.ProcessName;
        }
        catch (ArgumentException)
        {
            name = "exited";
        }
        catch (InvalidOperationException)
        {
            name = "unknown";
        }

        _processNames[processId] = name;
        return name;
    }

    /// <summary>Identifies a popup that has just been moved onto a mirror's monitor.</summary>
    /// <param name="window">The relocated window.</param>
    /// <param name="primaryX">
    /// The primary-screen x of the centre of the icon that opened it, so a second click on the
    /// same icon can be recognised as a request to close it.
    /// </param>
    internal sealed class FlyoutRelocatedEventArgs(nint window, int primaryX) : EventArgs
    {
        /// <summary>Gets the relocated window.</summary>
        internal nint Window { get; } = window;

        /// <summary>Gets the primary-screen x of the icon that opened it.</summary>
        internal int PrimaryX { get; } = primaryX;
    }
}
