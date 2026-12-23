using OpenTP.Simulation.Animation;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class CompactTransformTimebaseTests
{
    [Fact]
    public void OneSecondUsesConfiguredGameTicksForTransformPlayback()
    {
        Assert.Equal(30.03, CompactTransformTimebase.ElapsedMillisecondsToTicks(1000.0, 33.3), 2);
    }

    [Fact]
    public void ThirtyFiveConfiguredTicksConvertToAboutElevenHundredMilliseconds()
    {
        Assert.Equal(1165.5, CompactTransformTimebase.TicksToMilliseconds(35.0, 33.3), 1);
    }

    [Fact]
    public void TickRateUsesTheExistingRuntimeMinimumClamp()
    {
        Assert.Equal(10000.0, CompactTransformTimebase.ElapsedMillisecondsToTicks(1000.0, 0.0), 3);
    }

    [Fact]
    public void ThirtyFpsRenderStepAtUnitCompactSpeedAdvancesAboutOneTrackTick()
    {
        double elapsedMs = CompactTransformTimebase.ScaleFrameDeltaMilliseconds(1.0 / 30.0, 1.0);
        Assert.Equal(1.0, CompactTransformTimebase.ElapsedMillisecondsToTicks(elapsedMs, 33.3), 2);
    }

    [Fact]
    public void ExplicitCompactSpeedMultiplierScalesTheFrameDelta()
    {
        double elapsedMs = CompactTransformTimebase.ScaleFrameDeltaMilliseconds(1.0 / 30.0, 2.0);
        Assert.Equal(2.0, CompactTransformTimebase.ElapsedMillisecondsToTicks(elapsedMs, 33.3), 2);
    }
}
