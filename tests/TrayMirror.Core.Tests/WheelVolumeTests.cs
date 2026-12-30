using TrayMirror.Core.Input;
using Xunit;

namespace TrayMirror.Core.Tests;

public class WheelVolumeTests
{
    [Theory]
    [InlineData(0.34f, 120, 0.36f)]
    [InlineData(0.34f, -120, 0.32f)]
    [InlineData(0.34f, 240, 0.38f)]
    public void Apply_MovesTwoPointsPerNotch(float level, int delta, float expected)
    {
        Assert.Equal(expected, WheelVolume.Apply(level, delta), 3);
    }

    [Fact]
    public void Apply_AddsUpTheSmallDeltasOfAHighResolutionWheel()
    {
        // Four deltas of 30 are one notch, and must move the volume as one notch does.
        float level = 0.50f;
        for (int i = 0; i < 4; i++)
        {
            level = WheelVolume.Apply(level, 30);
        }

        Assert.Equal(0.52f, level, 3);
    }

    [Theory]
    [InlineData(0.99f, 120, 1.0f)]
    [InlineData(0.01f, -120, 0.0f)]
    [InlineData(1.0f, 1200, 1.0f)]
    public void Apply_StaysWithinZeroAndOne(float level, int delta, float expected)
    {
        Assert.Equal(expected, WheelVolume.Apply(level, delta), 3);
    }
}
