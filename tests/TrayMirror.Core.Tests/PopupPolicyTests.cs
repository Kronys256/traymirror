using TrayMirror.Core.Geometry;
using TrayMirror.Core.Relocation;
using Xunit;
using static TrayMirror.Core.Tests.RelocationFixtures;

namespace TrayMirror.Core.Tests;

public class PopupPolicyTests
{
    [Fact]
    public void Evaluate_AcceptsSteamsMenu_ThoughItOverlapsTheTaskbar()
    {
        // The earlier relocator rejected this: its bottom edge (1056) is below the taskbar's top
        // edge (1032), and a negative gap failed the shape rule. Menus opened at the cursor do that.
        PopupVerdict verdict = PopupPolicy.Evaluate(Popup(SteamMenu), ClickOn(TestMachineGeometry.Steam));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Relocate, PopupReason.Accepted), verdict);
    }

    [Fact]
    public void Evaluate_AcceptsDiscordsMenu_ThoughItRunsOffTheScreen()
    {
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(DiscordMenu, "Chrome_WidgetWin_1"),
            ClickOn(TestMachineGeometry.Discord));

        Assert.Equal(PopupVerdictKind.Relocate, verdict.Kind);
    }

    [Fact]
    public void Evaluate_AcceptsTheQuickSettingsPanel()
    {
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(QuickSettings, "ControlCenterWindow"),
            ClickOn(TestMachineGeometry.Volume));

        Assert.Equal(PopupVerdictKind.Relocate, verdict.Kind);
    }

    [Fact]
    public void Evaluate_AcceptsTheOverflowFlyoutAndAWin32Menu()
    {
        Assert.Equal(
            PopupVerdictKind.Relocate,
            PopupPolicy.Evaluate(Popup(OverflowFlyout, "TopLevelWindowForOverflowXamlIsland"), ClickOn(TestMachineGeometry.Chevron)).Kind);

        Assert.Equal(
            PopupVerdictKind.Relocate,
            PopupPolicy.Evaluate(Popup(WindowsUpdateMenu, "#32768"), ClickOn(TestMachineGeometry.WindowsUpdate)).Kind);
    }

    [Fact]
    public void Evaluate_WaitsForAPopupShownAtZeroSize()
    {
        // Measured: the volume menu and the input language list are shown as 0x0
        // Xaml_WindowedPopupClass windows and only sized afterwards.
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(PixelRect.Empty, "Xaml_WindowedPopupClass"),
            ClickOn(TestMachineGeometry.Volume));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Wait, PopupReason.NotSizedYet), verdict);
    }

    [Fact]
    public void Evaluate_WaitsForAPopupParkedOffScreen()
    {
        // Measured: Steam shows its menu host at (32767,32767) and positions it afterwards.
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(PixelRect.FromSize(32767, 32767, 208, 456)),
            ClickOn(TestMachineGeometry.Steam));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Wait, PopupReason.OffScreen), verdict);
    }

    [Fact]
    public void Evaluate_LeavesAPopupAlreadyOnTheClickedMonitor()
    {
        // Measured: KDriveProgress positions its popup from the cursor, which UI Automation's
        // Invoke leaves on the mirror, so it opens on the AOC unaided.
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(new PixelRect(3312, 421, 3828, 1020), "WindowsForms10.Window.8.app.0.141b42a_r6_ad1"),
            ClickOn(new PixelRect(1694, 1032, 1726, 1080)));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Wait, PopupReason.AlreadyOnTarget), verdict);
    }

    [Fact]
    public void Evaluate_IgnoresAWindowFarFromTheIcon()
    {
        // The earlier relocator moved this 391x26 Chromium bar at the far left by mistake.
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(new PixelRect(45, 1006, 436, 1032), "Chrome_WidgetWin_1"),
            ClickOn(TestMachineGeometry.Steam));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Wait, PopupReason.FarFromIcon), verdict);
    }

    [Fact]
    public void Evaluate_IgnoresAWindowHighUpTheScreen()
    {
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(new PixelRect(1600, 100, 1800, 400)),
            ClickOn(TestMachineGeometry.Steam));

        Assert.Equal(PopupReason.FarFromIcon, verdict.Reason);
    }

    [Theory]
    [InlineData(0, 0, 3840, 1080)]
    [InlineData(0, 0, 1920, 1080)]
    public void Evaluate_IgnoresHostsAndOverlays(int left, int top, int right, int bottom)
    {
        // The input switcher's dismiss overlay spans both monitors and its host fills the primary.
        PopupVerdict verdict = PopupPolicy.Evaluate(
            Popup(new PixelRect(left, top, right, bottom), "Shell_InputSwitchDismissOverlay"),
            ClickOn(new PixelRect(1726, 1032, 1770, 1080)));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Wait, PopupReason.HostSized), verdict);
    }

    [Fact]
    public void Evaluate_RejectsAMainWindow_EvenRestoredNearTheTray()
    {
        // Steam's library or Discord's chat window opened from their icons are out of scope.
        var main = new PopupCandidate(
            200,
            "Chrome_WidgetWin_1",
            new PixelRect(1100, 400, 1900, 1000),
            MainStyle,
            0,
            HasOwner: false,
            IsOwnProcess: false,
            IsVisible: true,
            IsCloaked: false,
            PopupEvent.Shown);

        PopupVerdict verdict = PopupPolicy.Evaluate(main, ClickOn(TestMachineGeometry.Discord));

        Assert.Equal(new PopupVerdict(PopupVerdictKind.Reject, PopupReason.MainWindow), verdict);
    }

    [Fact]
    public void Evaluate_AcceptsAFramelessUnownedPopup()
    {
        // No frame, so not a main window even though it would technically get a taskbar button.
        PopupCandidate popup = Popup(SteamMenu) with { HasOwner = false, ExStyle = 0 };

        Assert.Equal(PopupVerdictKind.Relocate, PopupPolicy.Evaluate(popup, ClickOn(TestMachineGeometry.Steam)).Kind);
    }

    [Fact]
    public void Evaluate_DoesNotTreatAMeasuredShellFlyoutAsAMainWindow()
    {
        PopupCandidate panel = Popup(QuickSettings, "ControlCenterWindow") with
        {
            Style = MainStyle,
            HasOwner = false,
            ExStyle = 0,
        };

        Assert.Equal(PopupVerdictKind.Relocate, PopupPolicy.Evaluate(panel, ClickOn(TestMachineGeometry.Volume)).Kind);
    }

    [Fact]
    public void Evaluate_RejectsChildWindowsAndItsOwnWindows()
    {
        RelocationContext click = ClickOn(TestMachineGeometry.Steam);

        Assert.Equal(
            new PopupVerdict(PopupVerdictKind.Reject, PopupReason.ChildWindow),
            PopupPolicy.Evaluate(Popup(SteamMenu) with { Style = WindowStyles.Child }, click));

        Assert.Equal(
            new PopupVerdict(PopupVerdictKind.Reject, PopupReason.OwnProcess),
            PopupPolicy.Evaluate(Popup(SteamMenu) with { IsOwnProcess = true }, click));
    }

    [Fact]
    public void Evaluate_WaitsForHiddenAndCloakedWindows()
    {
        RelocationContext click = ClickOn(TestMachineGeometry.Steam);

        Assert.Equal(PopupReason.NotVisible, PopupPolicy.Evaluate(Popup(SteamMenu) with { IsVisible = false }, click).Reason);
        Assert.Equal(PopupReason.Cloaked, PopupPolicy.Evaluate(Popup(SteamMenu) with { IsCloaked = true }, click).Reason);
    }

    [Theory]
    [InlineData(1694, true)]
    [InlineData(1695, false)]
    [InlineData(1334, true)]
    [InlineData(1333, false)]
    public void IsNearIcon_AllowsHorizontalReachEitherSideOfTheIcon(int left, bool expected)
    {
        // Steam's icon spans 1598 to 1630. A 200 pixel wide popup may start up to 64 pixels right
        // of 1630, or end up to 64 pixels left of 1598.
        Assert.Equal(expected, PopupPolicy.IsNearIcon(
            PixelRect.FromSize(left, 800, 200, 200),
            ClickOn(TestMachineGeometry.Steam)));
    }

    [Fact]
    public void IsMostlyInside_NeedsMoreThanHalf()
    {
        var monitor = new PixelRect(0, 0, 100, 100);

        Assert.True(PopupPolicy.IsMostlyInside(new PixelRect(40, 0, 140, 10), monitor));
        Assert.False(PopupPolicy.IsMostlyInside(new PixelRect(50, 0, 150, 10), monitor));
        Assert.False(PopupPolicy.IsMostlyInside(PixelRect.Empty, monitor));
    }
}
