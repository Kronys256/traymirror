using TrayMirror.Core.Scheduling;
using Xunit;

namespace TrayMirror.Core.Tests;

public class RebuildCoalescerTests
{
    private static readonly DateTimeOffset _start = new(2026, 8, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _window = TimeSpan.FromMilliseconds(250);

    [Fact]
    public void TryTake_ReturnsNothing_WhenNothingHasBeenRequested()
    {
        var coalescer = new RebuildCoalescer(_window);

        Assert.False(coalescer.TryTake(_start + TimeSpan.FromSeconds(10), out RebuildReasons reasons));
        Assert.Equal(RebuildReasons.None, reasons);
    }

    [Fact]
    public void TryTake_WaitsForTheQuietWindow()
    {
        var coalescer = new RebuildCoalescer(_window);
        coalescer.Request(RebuildReasons.DisplayChange, _start);

        Assert.False(coalescer.TryTake(_start + TimeSpan.FromMilliseconds(249), out _));
        Assert.True(coalescer.TryTake(_start + TimeSpan.FromMilliseconds(250), out RebuildReasons reasons));
        Assert.Equal(RebuildReasons.DisplayChange, reasons);
    }

    [Fact]
    public void Request_RestartsTheQuietWindow()
    {
        // A rapid unplug and replug arrives as several messages. Rebuilding on each one would tear
        // down and re-register thumbnails against a taskbar that is still moving.
        var coalescer = new RebuildCoalescer(_window);

        coalescer.Request(RebuildReasons.DisplayChange, _start);
        coalescer.Request(RebuildReasons.DisplayChange, _start + TimeSpan.FromMilliseconds(200));

        Assert.False(coalescer.TryTake(_start + TimeSpan.FromMilliseconds(400), out _));
        Assert.True(coalescer.TryTake(_start + TimeSpan.FromMilliseconds(450), out _));
    }

    [Fact]
    public void Request_CombinesReasons()
    {
        var coalescer = new RebuildCoalescer(_window);

        coalescer.Request(RebuildReasons.TaskbarCreated, _start);
        coalescer.Request(RebuildReasons.DisplayChange, _start);
        coalescer.Request(RebuildReasons.DpiChange, _start);

        Assert.True(coalescer.TryTake(_start + _window, out RebuildReasons reasons));
        Assert.True(reasons.HasFlag(RebuildReasons.TaskbarCreated));
        Assert.True(reasons.HasFlag(RebuildReasons.DisplayChange));
        Assert.True(reasons.HasFlag(RebuildReasons.DpiChange));
    }

    [Fact]
    public void TryTake_ClearsWhatItReturned()
    {
        var coalescer = new RebuildCoalescer(_window);
        coalescer.Request(RebuildReasons.Configuration, _start);

        Assert.True(coalescer.TryTake(_start + _window, out _));
        Assert.False(coalescer.HasPending);
        Assert.False(coalescer.TryTake(_start + TimeSpan.FromSeconds(5), out _));
    }

    [Fact]
    public void Request_WithNoReason_ChangesNothing()
    {
        var coalescer = new RebuildCoalescer(_window);

        coalescer.Request(RebuildReasons.None, _start);

        Assert.False(coalescer.HasPending);
    }

    [Fact]
    public void Clear_DiscardsWhatIsPending()
    {
        var coalescer = new RebuildCoalescer(_window);
        coalescer.Request(RebuildReasons.TrayBoundaries, _start);

        coalescer.Clear();

        Assert.False(coalescer.HasPending);
        Assert.False(coalescer.TryTake(_start + _window, out _));
    }

    [Fact]
    public void DueAt_IsNull_WhenNothingIsPending()
    {
        var coalescer = new RebuildCoalescer(_window);

        Assert.Null(coalescer.DueAt);
    }

    [Fact]
    public void DueAt_MovesWithEachRequest_AndIsWhenTryTakeSucceeds()
    {
        // The shell sets a one-shot timer for DueAt instead of ticking every 100 ms to ask.
        var coalescer = new RebuildCoalescer(_window);

        coalescer.Request(RebuildReasons.DisplayChange, _start);
        Assert.Equal(_start + _window, coalescer.DueAt);

        coalescer.Request(RebuildReasons.DisplayChange, _start + TimeSpan.FromMilliseconds(100));
        DateTimeOffset due = coalescer.DueAt!.Value;
        Assert.Equal(_start + TimeSpan.FromMilliseconds(350), due);

        Assert.False(coalescer.TryTake(due - TimeSpan.FromTicks(1), out _));
        Assert.True(coalescer.TryTake(due, out _));
        Assert.Null(coalescer.DueAt);
    }

    [Theory]
    [InlineData(RebuildReasons.TaskbarCreated, true)]
    [InlineData(RebuildReasons.SessionChange, true)]
    [InlineData(RebuildReasons.PowerResume, true)]
    [InlineData(RebuildReasons.DisplayChange | RebuildReasons.PowerResume, true)]
    [InlineData(RebuildReasons.DisplayChange, false)]
    [InlineData(RebuildReasons.TrayBoundaries | RebuildReasons.Configuration | RebuildReasons.DpiChange, false)]
    [InlineData(RebuildReasons.None, false)]
    public void InvalidateThumbnails_IsTrueOnlyWhenHandlesMayBeDead(RebuildReasons reasons, bool expected)
    {
        Assert.Equal(expected, reasons.InvalidateThumbnails());
    }

    [Fact]
    public void Constructor_RejectsANegativeWindow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RebuildCoalescer(TimeSpan.FromSeconds(-1)));
    }
}
