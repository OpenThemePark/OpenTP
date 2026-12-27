namespace OpenTP.Simulation.Rides;

/// <summary>Inc 00683900, new 0x0b or 0x10 track roots on an empty upper layer.
/// This is only the lower-layer filter. Ownership, footprint bounds, money,
/// existing sections, special object priority and station logic stay with the caller.</summary>
public static class NativeKartLand
{
    /// <summary>Check all four ground cells under a 2×2 root. The final root of
    /// each drag, including a one-root action, has stricter queue protection
    /// (00685346/0068543b set 00b21a30). No slope test in this query.</summary>
    public static bool AllowsGroundCell(int type, ushort flags, uint occupied, bool lastRoot)
    {
        if ((flags & 0x40) != 0 || occupied != 0) return false; // 00683aca..00683b3a
        if (type is 4 or 5 or 7 or 9 or 10 or 21 or 30) return false; // 006839a8..00683ac2
        return !lastRoot || (type != 3 && (flags & 0x20) == 0); // 00684164..006841df
    }

    /// <summary>004c9b60 and 004c39ac with shape 2×2, flags 0x33a. All nine
    /// grid vertices contribute regardless of rotation or footprint mask.</summary>
    public static float ModelHeight(ReadOnlySpan<float> corners)
    {
        if (corners.Length != 9) throw new ArgumentException("Expected nine terrain corners", nameof(corners));
        float low = 10000, high = -10000;
        foreach (float height in corners)
        {
            if (!float.IsFinite(height)) throw new ArgumentOutOfRangeException(nameof(corners));
            if (height < low) low = height;
            if (height > high) high = height;
        }
        return (float)(((double)low + high) * 0.5);
    }
}
