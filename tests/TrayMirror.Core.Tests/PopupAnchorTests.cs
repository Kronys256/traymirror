using TrayMirror.Core.Geometry;
using TrayMirror.Core.Relocation;
using Xunit;
using static TrayMirror.Core.Tests.RelocationFixtures;

namespace TrayMirror.Core.Tests;

public class PopupAnchorTests
{
    [Fact]
    public void Place_PutsQuickSettingsFlushRight_AsTheEarlierRelocatorDid()
    {
        // The earlier relocator logged (3456,0) for this panel on the test machine.
        PixelRect placed = PopupAnchor.Place(QuickSettings, ClickOn(TestMachineGeometry.Volume));

        Assert.Equal(new PixelRect(3456, 0, 3840, 1032), placed);
    }

    [Fact]
    public void Place_RestsAnOverlappingMenuOnTheTargetTaskbar()
    {
        // Steam's menu starts 3 pixels left of its icon's centre (1614) and overlaps the taskbar.
        PixelRect placed = PopupAnchor.Place(SteamMenu, ClickOn(TestMachineGeometry.Steam));

        Assert.Equal(PixelRect.FromSize(3539, 576, 208, 456), placed);
        Assert.Equal(1032, placed.Bottom);
    }

    [Fact]
    public void Place_KeepsAMenuThatRanOffTheScreenOnTheWorkArea()
    {
        PixelRect placed = PopupAnchor.Place(DiscordMenu, ClickOn(TestMachineGeometry.Discord));

        Assert.Equal(PixelRect.FromSize(3544, 814, 268, 218), placed);
    }

    [Fact]
    public void Place_KeepsTheOverflowFlyoutAboveTheMirroredChevron()
    {
        PixelRect placed = PopupAnchor.Place(OverflowFlyout, ClickOn(TestMachineGeometry.Chevron));

        Assert.Equal(PixelRect.FromSize(3393, 878, 234, 154), placed);
    }

    [Fact]
    public void Place_KeepsTheGapThePopupChose()
    {
        // OneDrive rests 12 pixels above the taskbar.
        PixelRect placed = PopupAnchor.Place(OneDrivePanel, ClickOn(new PixelRect(1630, 1032, 1662, 1080)));

        Assert.Equal(1020, placed.Bottom);
    }

    [Fact]
    public void Place_PutsAMenuPushedAgainstTheRightEdgeAgainstTheTargetsRightEdge()
    {
        PixelRect placed = PopupAnchor.Place(WindowsUpdateMenu, ClickOn(TestMachineGeometry.WindowsUpdate));

        Assert.Equal(PixelRect.FromSize(3548, 950, 292, 82), placed);
    }

    [Fact]
    public void Place_WorksOnAMonitorLeftOfThePrimary()
    {
        // Negative coordinates: the secondary at (-1920,0), as on gitWRLD999's measuring machine.
        var mirrorIcon = new PixelRect(-288, 1032, -256, 1080);
        RelocationContext click = ClickOn(TestMachineGeometry.Steam) with
        {
            TargetMonitor = new PixelRect(-1920, 0, 0, 1080),
            TargetWorkArea = new PixelRect(-1920, 0, 0, 1032),
            MirrorIcon = mirrorIcon,
        };

        Assert.Equal(new PixelRect(-384, 0, 0, 1032), PopupAnchor.Place(QuickSettings, click));
        Assert.Equal(PixelRect.FromSize(-275, 576, 208, 456), PopupAnchor.Place(SteamMenu, click));
    }

    [Fact]
    public void Place_WorksOnAMonitorAboveThePrimary()
    {
        RelocationContext click = ClickOn(TestMachineGeometry.Steam) with
        {
            TargetMonitor = new PixelRect(0, -1080, 1920, 0),
            TargetWorkArea = new PixelRect(0, -1080, 1920, -48),
            MirrorIcon = new PixelRect(1598, -48, 1630, 0),
        };

        PixelRect placed = PopupAnchor.Place(SteamMenu, click);

        Assert.Equal(-48, placed.Bottom);
        Assert.Equal(1611, placed.Left);
    }

    [Fact]
    public void Place_FollowsADifferentTaskbarHeight()
    {
        // A 40 pixel taskbar on the target leaves its working area 8 pixels lower.
        RelocationContext click = ClickOn(TestMachineGeometry.Steam) with
        {
            TargetWorkArea = new PixelRect(1920, 0, 3840, 1040),
        };

        Assert.Equal(1040, PopupAnchor.Place(SteamMenu, click).Bottom);
    }

    [Fact]
    public void Place_PullsAPopupBackFromTheTargetsRightEdge()
    {
        // A 600 pixel popup centred on an icon near the right edge would overhang the monitor.
        RelocationContext click = ClickOn(TestMachineGeometry.Volume);
        var wide = PixelRect.FromSize(1514, 700, 600, 300);

        PixelRect placed = PopupAnchor.Place(wide, click);

        Assert.Equal(3840, placed.Right);
        Assert.Equal(600, placed.Width);
    }

    [Fact]
    public void Place_AlignsAPopupWiderThanTheWorkAreaToItsLeftEdge()
    {
        RelocationContext click = ClickOn(TestMachineGeometry.Steam);
        var huge = PixelRect.FromSize(100, 0, 2000, 1000);

        PixelRect placed = PopupAnchor.Place(huge, click);

        Assert.Equal(1920, placed.Left);
        Assert.Equal(2000, placed.Width);
    }

    [Fact]
    public void Place_NeverPutsAPopupUnderTheTargetTaskbar()
    {
        RelocationContext click = ClickOn(TestMachineGeometry.Steam);

        foreach (PixelRect popup in new[] { SteamMenu, DiscordMenu, QuickSettings, OverflowFlyout, WindowsUpdateMenu })
        {
            Assert.True(PopupAnchor.Place(popup, click).Bottom <= TestMachineGeometry.SecondaryWorkArea.Bottom);
        }
    }

    [Fact]
    public void Clamp_LeavesARectangleAlreadyInside()
    {
        var inside = new PixelRect(2000, 100, 2200, 300);

        Assert.Equal(inside, PopupAnchor.Clamp(inside, TestMachineGeometry.SecondaryWorkArea));
    }
}
