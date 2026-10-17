using TrayMirror.Core.Geometry;
using TrayMirror.Core.Relocation;
using Xunit;
using static TrayMirror.Core.Tests.RelocationFixtures;

namespace TrayMirror.Core.Tests;

public class RelocationSessionTests
{
    private static readonly DateTimeOffset _click = new(2026, 10, 17, 12, 27, 20, TimeSpan.Zero);

    private static RelocationSession ArmedOnSteam()
    {
        var session = new RelocationSession();
        session.Arm(ClickOn(TestMachineGeometry.Steam), _click);
        return session;
    }

    private static DateTimeOffset At(int milliseconds)
    {
        return _click + TimeSpan.FromMilliseconds(milliseconds);
    }

    [Fact]
    public void Observe_DoesNothing_BeforeAnyClick()
    {
        var session = new RelocationSession();

        RelocationStep step = session.Observe(Popup(SteamMenu), _click);

        Assert.Equal(RelocationStepKind.Inactive, step.Kind);
        Assert.Equal(SessionReason.NotArmed, step.Session);
    }

    [Fact]
    public void Observe_MovesAnAcceptedPopup()
    {
        RelocationSession session = ArmedOnSteam();

        RelocationStep step = session.Observe(Popup(SteamMenu), At(80));

        Assert.Equal(RelocationStepKind.Move, step.Kind);
        Assert.Equal(PixelRect.FromSize(3539, 576, 208, 456), step.Target);
        Assert.Equal(0, step.Correction);
    }

    [Fact]
    public void Observe_MovesEveryQualifyingWindow_NotOnlyTheFirst()
    {
        RelocationSession session = ArmedOnSteam();

        Assert.Equal(RelocationStepKind.Move, session.Observe(Popup(SteamMenu, window: 1), At(50)).Kind);
        Assert.Equal(RelocationStepKind.Move, session.Observe(Popup(SteamMenu, window: 2), At(60)).Kind);
    }

    [Fact]
    public void Observe_FollowsAPopupShownOffScreenAndPlacedAfterwards()
    {
        // Measured on Steam: shown at (32767,32767), then moved into place.
        RelocationSession session = ArmedOnSteam();

        RelocationStep shown = session.Observe(Popup(PixelRect.FromSize(32767, 32767, 208, 456)), At(78));
        RelocationStep placed = session.Observe(Popup(SteamMenu, moved: true), At(95));

        Assert.Equal(RelocationStepKind.Ignore, shown.Kind);
        Assert.Equal(PopupReason.OffScreen, shown.Verdict.Reason);
        Assert.Equal(RelocationStepKind.Move, placed.Kind);
    }

    [Fact]
    public void Observe_FollowsAPopupShownAtZeroSize()
    {
        RelocationSession session = new();
        session.Arm(ClickOn(TestMachineGeometry.Volume), _click);

        RelocationStep shown = session.Observe(Popup(PixelRect.Empty, "Xaml_WindowedPopupClass"), At(5));
        RelocationStep sized = session.Observe(
            Popup(new PixelRect(1600, 800, 1900, 1020), "Xaml_WindowedPopupClass", moved: true),
            At(30));

        Assert.Equal(PopupReason.NotSizedYet, shown.Verdict.Reason);
        Assert.Equal(RelocationStepKind.Move, sized.Kind);
    }

    [Fact]
    public void Observe_StopsLooking_WhenTheArmWindowPassesWithNothingMoved()
    {
        RelocationSession session = ArmedOnSteam();

        RelocationStep late = session.Observe(Popup(SteamMenu), At(1501));

        Assert.Equal(RelocationStepKind.Inactive, late.Kind);
        Assert.Equal(SessionReason.Expired, late.Session);
        Assert.Null(session.Context);
    }

    [Fact]
    public void Observe_StaysArmed_WhileAMovedWindowIsOpen()
    {
        // A submenu opened several seconds later from a relocated menu still follows it.
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu, window: 1), At(80));

        RelocationStep submenu = session.Observe(Popup(SteamMenu, "#32768", window: 2), At(5000));

        Assert.Equal(RelocationStepKind.Move, submenu.Kind);
    }

    [Fact]
    public void Observe_EndsTheHold_OnceTheMovedWindowCloses()
    {
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu, window: 1), At(80));

        Assert.True(session.Forget(1));
        RelocationStep after = session.Observe(Popup(SteamMenu, window: 2), At(5000));

        Assert.Equal(RelocationStepKind.Inactive, after.Kind);
    }

    [Fact]
    public void Observe_EndsTheHold_AfterItsLimitEvenWithAWindowOpen()
    {
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu, window: 1), At(80));

        Assert.True(session.IsActive(At(30_000)));
        Assert.False(session.IsActive(At(30_001)));
    }

    [Fact]
    public void Observe_IgnoresItsOwnMove()
    {
        // SetWindowPos raises a location change for the window traymirror just moved.
        RelocationSession session = ArmedOnSteam();
        RelocationStep first = session.Observe(Popup(SteamMenu), At(80));

        RelocationStep echo = session.Observe(Popup(first.Target, moved: true), At(81));

        Assert.Equal(RelocationStepKind.Ignore, echo.Kind);
        Assert.Equal(SessionReason.OwnMove, echo.Session);
    }

    [Fact]
    public void Observe_PutsBackAWindowThatSnapsBackToThePrimary()
    {
        RelocationSession session = ArmedOnSteam();
        RelocationStep first = session.Observe(Popup(SteamMenu), At(80));

        RelocationStep corrected = session.Observe(Popup(SteamMenu, moved: true), At(300));

        Assert.Equal(RelocationStepKind.Move, corrected.Kind);
        Assert.Equal(first.Target, corrected.Target);
        Assert.Equal(1, corrected.Correction);
    }

    [Fact]
    public void Observe_StopsContesting_AfterTheCorrectionLimit()
    {
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu), At(80));

        for (int i = 1; i <= 3; i++)
        {
            RelocationStep step = session.Observe(Popup(SteamMenu, moved: true), At(80 + (i * 100)));
            Assert.Equal(i, step.Correction);
        }

        RelocationStep fourth = session.Observe(Popup(SteamMenu, moved: true), At(500));

        Assert.Equal(RelocationStepKind.Ignore, fourth.Kind);
        Assert.Equal(SessionReason.CorrectionLimit, fourth.Session);
    }

    [Fact]
    public void Observe_StopsContesting_AfterTheSnapBackWindow()
    {
        var session = new RelocationSession(RelocationTimings.Default with { SnapBackWindow = TimeSpan.FromSeconds(1) });
        session.Arm(ClickOn(TestMachineGeometry.Steam), _click);
        _ = session.Observe(Popup(SteamMenu), At(80));

        RelocationStep late = session.Observe(Popup(SteamMenu, moved: true), At(1081));

        Assert.Equal(SessionReason.Settled, late.Session);
    }

    [Fact]
    public void Observe_PutsBackAMenuThatReturnsToThePrimaryAsItCloses()
    {
        // Measured on Steam: its menu moved itself back to the primary 1.6 s after the click, as
        // it closed, and flashed there while a one-second watch was already over.
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu), At(70));

        RelocationStep closing = session.Observe(Popup(SteamMenu, moved: true), At(1605));

        Assert.Equal(RelocationStepKind.Move, closing.Kind);
    }

    [Fact]
    public void Observe_GivesUpOnAWindowItsOwnerReAnchors()
    {
        // Measured on Explorer's XAML popups: back at the same rectangle 2 to 8 ms after each move.
        var popup = new PixelRect(1645, 913, 1918, 1038);
        var session = new RelocationSession();
        session.Arm(ClickOn(TestMachineGeometry.Volume), _click);

        RelocationStep moved = session.Observe(Popup(popup, "Xaml_WindowedPopupClass"), At(11));
        RelocationStep first = session.Observe(Popup(popup, "Xaml_WindowedPopupClass", moved: true), At(15));
        RelocationStep second = session.Observe(Popup(popup, "Xaml_WindowedPopupClass", moved: true), At(20));
        RelocationStep later = session.Observe(Popup(popup, "Xaml_WindowedPopupClass", moved: true), At(400));

        Assert.Equal(RelocationStepKind.Move, moved.Kind);
        Assert.Equal(1, first.Correction);
        Assert.Equal(SessionReason.Anchored, second.Session);
        Assert.Equal(SessionReason.PreviouslyRejected, later.Session);
    }

    [Fact]
    public void Observe_KeepsCorrectingAWindowThatReturnsOnceThenMovesOn()
    {
        // Measured on Steam: back at its first rectangle 6 ms after the move, then somewhere new.
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu), At(70));

        RelocationStep first = session.Observe(Popup(SteamMenu, moved: true), At(76));
        RelocationStep second = session.Observe(Popup(SteamMenu.Offset(2, -6), moved: true), At(85));

        Assert.Equal(1, first.Correction);
        Assert.Equal(2, second.Correction);
    }

    [Fact]
    public void Observe_PullsAResizedWindowBackInsideTheTargetWorkArea()
    {
        // After a DPI change the application may grow its window past the bottom of the screen.
        RelocationSession session = ArmedOnSteam();
        RelocationStep first = session.Observe(Popup(SteamMenu), At(80));
        var grown = PixelRect.FromSize(first.Target.Left, first.Target.Top, 312, 684);

        RelocationStep corrected = session.Observe(Popup(grown, moved: true), At(200));

        Assert.Equal(RelocationStepKind.Move, corrected.Kind);
        Assert.Equal(1032, corrected.Target.Bottom);
        Assert.Equal(684, corrected.Target.Height);
    }

    [Fact]
    public void Observe_AcceptsAnAdjustmentThatStaysInPlace()
    {
        RelocationSession session = ArmedOnSteam();
        RelocationStep first = session.Observe(Popup(SteamMenu), At(80));
        PixelRect nudged = first.Target.Offset(4, 0);

        RelocationStep step = session.Observe(Popup(nudged, moved: true), At(120));
        RelocationStep echo = session.Observe(Popup(nudged, moved: true), At(130));

        Assert.Equal(SessionReason.StillInPlace, step.Session);
        Assert.Equal(SessionReason.OwnMove, echo.Session);
    }

    [Fact]
    public void Observe_StopsWatchingAWindowThatCloses()
    {
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu), At(80));

        RelocationStep hidden = session.Observe(Popup(SteamMenu) with { IsVisible = false }, At(400));

        Assert.Equal(SessionReason.Closed, hidden.Session);
        Assert.Equal(0, session.OpenWindowCount);
    }

    [Fact]
    public void Observe_RemembersARejection()
    {
        RelocationSession session = ArmedOnSteam();
        PopupCandidate main = Popup(SteamMenu) with { Style = MainStyle, HasOwner = false, ExStyle = 0 };

        RelocationStep first = session.Observe(main, At(50));
        RelocationStep again = session.Observe(main, At(60));

        Assert.Equal(PopupReason.MainWindow, first.Verdict.Reason);
        Assert.Equal(SessionReason.PreviouslyRejected, again.Session);
    }

    [Fact]
    public void Observe_MovesNoMoreThanTheWindowLimit()
    {
        RelocationSession session = ArmedOnSteam();

        for (nint window = 1; window <= 8; window++)
        {
            Assert.Equal(RelocationStepKind.Move, session.Observe(Popup(SteamMenu, window: window), At(50)).Kind);
        }

        Assert.Equal(SessionReason.WindowLimit, session.Observe(Popup(SteamMenu, window: 9), At(50)).Session);
    }

    [Fact]
    public void Arm_StartsAFreshSession()
    {
        RelocationSession session = ArmedOnSteam();
        _ = session.Observe(Popup(SteamMenu, window: 1), At(80));

        session.Arm(ClickOn(TestMachineGeometry.Discord), At(2000));

        Assert.Equal(0, session.OpenWindowCount);
        Assert.Equal(At(3500), session.EndsAt);
    }

    [Fact]
    public void Disarm_EndsTheSession()
    {
        RelocationSession session = ArmedOnSteam();

        session.Disarm();

        Assert.Null(session.EndsAt);
        Assert.Equal(RelocationStepKind.Inactive, session.Observe(Popup(SteamMenu), At(10)).Kind);
    }

    [Fact]
    public void EndsAt_ExtendsWhileAWindowIsOpen()
    {
        RelocationSession session = ArmedOnSteam();
        Assert.Equal(At(1500), session.EndsAt);

        _ = session.Observe(Popup(SteamMenu), At(80));

        Assert.Equal(At(30_000), session.EndsAt);
    }
}
