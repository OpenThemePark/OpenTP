using System;

namespace OpenTP.Simulation.Animation;

/// <summary>
/// Converts elapsed milliseconds into OpenTP's configured tick units for compact transform playback.
/// The 33.3-ms runtime tick is supported by the native evaluator's 0.03 scale and live Arabian
/// evidence, but exact owner-clock and native wait parity remain unverified. MD2 FrameDurationMs is
/// used by the separate morph-animation path.
/// </summary>
public static class CompactTransformTimebase
{
    public static double ScaleFrameDeltaMilliseconds(double deltaSeconds, double speedMultiplier)
    {
        return deltaSeconds * 1000.0 * Math.Max(0.01, speedMultiplier);
    }

    public static double ElapsedMillisecondsToTicks(double elapsedMilliseconds, double tickDurationMilliseconds)
    {
        return elapsedMilliseconds / Math.Max(0.1, tickDurationMilliseconds);
    }

    public static double TicksToMilliseconds(double ticks, double tickDurationMilliseconds)
    {
        return ticks * Math.Max(0.1, tickDurationMilliseconds);
    }
}
