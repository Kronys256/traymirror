using TrayMirror.Core.Geometry;
using TrayMirror.Core.Input;
using Xunit;

namespace TrayMirror.Core.Tests;

public class TrayIconLayoutTests
{
    private static TrayIconLayout Layout =>
        TrayIconLayout.FromButtons(TestMachineGeometry.Buttons, TestMachineGeometry.Strip);

    [Fact]
    public void FromButtons_KeepsTheStripButtonsInOrder()
    {
        IReadOnlyList<TrayIcon> icons = Layout.Icons;

        Assert.Equal(8, icons.Count);
        Assert.Equal(1566, icons[0].Bounds.Left);
        Assert.Equal(1802, icons[^1].Bounds.Left);
    }

    [Fact]
    public void FromButtons_DropsButtonsOutsideTheStrip()
    {
        // The probe reads the whole taskbar. Start, the task buttons and the clock are buttons too.
        var buttons = new TrayIcon[]
        {
            new(new PixelRect(0, 1032, 55, 1080), "ToggleButton"),
            new(new PixelRect(279, 1032, 323, 1080), "Taskbar.TaskListButtonAutomationPeer"),
            new(new PixelRect(1834, 1032, 1904, 1080), "SystemTray.OmniButton"),
            new(new PixelRect(1598, 1032, 1630, 1080), "SystemTray.NormalButton"),
        };

        var layout = TrayIconLayout.FromButtons(buttons, TestMachineGeometry.Strip);

        TrayIcon icon = Assert.Single(layout.Icons);
        Assert.Equal(1598, icon.Bounds.Left);
    }

    [Fact]
    public void FromButtons_DropsPanesWiderThanAnIcon()
    {
        var buttons = new TrayIcon[]
        {
            new(new PixelRect(1566, 1032, 1834, 1080), "TrayNotifyWnd"),
            new(new PixelRect(1566, 1032, 1598, 1080), "SystemTray.NormalButton"),
        };

        var layout = TrayIconLayout.FromButtons(buttons, TestMachineGeometry.Strip);

        Assert.Single(layout.Icons);
    }

    [Theory]
    [InlineData(1566, 1566)]
    [InlineData(1597, 1566)]
    [InlineData(1598, 1598)]
    [InlineData(1810, 1802)]
    public void IconAt_FindsTheIconUnderX(int x, int expectedLeft)
    {
        Assert.Equal(expectedLeft, Layout.IconAt(x)?.Bounds.Left);
    }

    [Fact]
    public void IconAt_ReturnsNull_InTheGapBetweenIcons()
    {
        // 1770 to 1774 is the gap between the language indicator and the network button.
        Assert.Null(Layout.IconAt(1772));
    }

    [Fact]
    public void IconBoundsAt_FallsBackToAStripHighSquareAroundX()
    {
        PixelRect bounds = TrayIconLayout.Empty.IconBoundsAt(TestMachineGeometry.Strip, 1700);

        Assert.Equal(new PixelRect(1676, 1032, 1724, 1080), bounds);
    }

    [Fact]
    public void IconBoundsAt_KeepsTheFallbackInsideTheStrip()
    {
        PixelRect bounds = TrayIconLayout.Empty.IconBoundsAt(TestMachineGeometry.Strip, 1830);

        Assert.Equal(1834, bounds.Right);
        Assert.Equal(48, bounds.Width);
    }

    [Theory]
    [InlineData("SystemTray.AccentButton", true)]
    [InlineData("SystemTray.OmniButtonRight", true)]
    [InlineData("SystemTray.NormalButton", false)]
    [InlineData("", false)]
    public void IsQuickSettings_MatchesTheNetworkAndVolumeClasses(string className, bool expected)
    {
        Assert.Equal(expected, new TrayIcon(TestMachineGeometry.Volume, className).IsQuickSettings);
    }

    [Fact]
    public void ToMirrorRect_MovesAnIconOntoTheMirror()
    {
        PixelRect mirrored = HitTestTranslator.ToMirrorRect(
            TestMachineGeometry.Strip,
            TestMachineGeometry.Mirror,
            TestMachineGeometry.Discord);

        Assert.Equal(TestMachineGeometry.OnMirror(TestMachineGeometry.Discord), mirrored);
    }

    [Fact]
    public void ToMirrorRect_ScalesWithASmallerMirror()
    {
        // A mirror at half the size, as on a secondary monitor at half the primary's DPI.
        var mirror = new PixelRect(3494, 1056, 3628, 1080);

        PixelRect mirrored = HitTestTranslator.ToMirrorRect(
            TestMachineGeometry.Strip,
            mirror,
            TestMachineGeometry.Discord);

        Assert.Equal(new PixelRect(3526, 1056, 3542, 1080), mirrored);
    }

    [Fact]
    public void ToMirrorRect_RejectsAnEmptyMirror()
    {
        Assert.Throws<ArgumentException>(() => HitTestTranslator.ToMirrorRect(
            TestMachineGeometry.Strip,
            PixelRect.Empty,
            TestMachineGeometry.Discord));
    }
}
