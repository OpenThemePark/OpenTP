namespace OpenTP.Simulation.FlyingRides;

/// <summary>Unported native services. Implementations must preserve call order and native numeric results.</summary>
public interface IFlyingRideMovementEnvironment : IFlyingRideNavigationEnvironment
{
    /// <summary>Pure, stable map globals (009d94b4/b8/bc/c0, 00a2abe4, 00a2ac44).</summary>
    FlyingRideNavigationMap Map { get; }
    /// <summary>Pure DWORD read at *(00b8ebf4)+4*index; no synthesized trigonometry.</summary>
    int ReadSineTable(int index);
    /// <summary>FILD signed wrapped DWORD; FSQRT; 0086fab0 __ftol, signed low EAX.</summary>
    int SqrtTruncated(int squared);
    /// <summary>
    /// Pure native FPATAN(z,x), multiply by the original double at scaleAddress,
    /// then 0086fab0 __ftol (signed low EAX). Scale is 0093f270 or 0093f280.
    /// Do not replace with an assumed radians-to-angle conversion.
    /// </summary>
    int AtanScaledTruncated(int z, int x, uint scaleAddress);
    /// <summary>006b2080: population gate, called before the twenty-slot scan.</summary>
    void Populate(int owner, FlyingRideIslandState island);
    /// <summary>006b2470: ordered animation boundary; may mutate the supplied image.</summary>
    void SetAnimation(int owner, FlyingRideIslandState island, int slot, int animation, int p0, int p1);
    /// <summary>00409db3 -> 006b0cd0. Always called, even when slot handle is zero.</summary>
    int ResolveResource(int type, int selector);
    /// <summary>0040881e -> 00652390. Returned opaque handle replaces slot+e0.</summary>
    int AdjustResource(int handle, int resource, int amount);
    /// <summary>0040c63a -> 00652c40. Positions have signed /300 conversion already applied.</summary>
    int MoveResource(int handle, int x, int y, int z);
    /// <summary>006b5000: state has already become zero; integration still follows this call.</summary>
    void RemoveSlot(int owner, FlyingRideIslandState island, int slot);
}

public static class FlyingRideMovementCore
{
    private sealed class Cells(FlyingRideIslandState image, int start = 0)
    {
        public int this[int word] { get => image.Read(start + word * 4); set => image.Write(start + word * 4, value); }
    }

    /// <summary>The per-owner body of Game.exe:006b25f0. Engine callbacks are mandatory, never emulated here.</summary>
    public static void TickIsland(int owner, FlyingRideIslandState island, IFlyingRideMovementEnvironment environment)
    {
        unchecked
        {
            var a = new Cells(island);
            // The native orbit helper resolves s[0] through the global owner table.
            // This per-owner entry deliberately rejects cross-owner/corrupt images
            // rather than silently using a different island for that lookup.
            for (int i = 0; i < FlyingRideIslandState.SlotCount; i++)
            {
                var slot = new Cells(island, 0x5c + i * 0xe4);
                if (slot[0x20] < 0 || slot[0x20] > 9)
                    throw new NotSupportedException($"Unsupported flight state {slot[0x20]} in slot {i}.");
                if (slot[0x20] != 0 && slot[0] != owner)
                    throw new NotSupportedException($"Slot {i} belongs to owner {slot[0]}, not {owner}; cross-owner lookup requires the native registry.");
            }
            if (a[3] < a[0]) environment.Populate(owner, island);
            for (int i = 0; i < FlyingRideIslandState.SlotCount; i++)
            {
                var s = new Cells(island, 0x5c + i * 0xe4);
                if (s[0x20] == 0) continue;
                for (int j = 1; j <= 6; j++) s[j + 6] = s[j];
                if (i > 0 && a[0] < a[3] && a[3] > 1) s[0x2d] = 1;
                switch (s[0x20])
                {
                    case 1:
                        s[5] /= 2;
                        Resource(a, s, environment, 80);
                        if (a[15] == 0 && s[0x2e] == 0 && (a[14] != 0 || i != 0 || a[3] != 1))
                        {
                            s[0x20] = 2;
                            s[0x1f] = Abs32(environment.NextRandom()) % 100 + a[10];
                            s[0x21] = a[4];
                            int angle = a[0x11] == 0 ? s[4] : a[0x10];
                            s[0x13] = a[5] + environment.ReadSineTable((angle + 0x400) & 0xfff) * 20000 / 1024;
                            s[0x15] = a[7] + environment.ReadSineTable(angle & 0xfff) * 20000 / 1024;
                            int Height() => FlyingRideNavigationCore.SampleWorldHeight(s[0x13], s[0x15], environment.Map, environment);
                            int y = a[6] + 5000;
                            if (y <= Height() + 5000) y = Height() + 5000;
                            if (y < 14000) s[0x14] = 14000;
                            else
                            {
                                y = a[6] + 5000;
                                if (y <= Height() + 5000) y = Height() + 5000;
                                s[0x14] = y;
                            }
                        }
                        break;
                    case 2:
                        environment.SetAnimation(owner, island, i, 4, 0, 1);
                        Resource(a, s, environment, 15);
                        if (s[0x14] <= s[2])
                        {
                            a[11] = 0;
                            if (s[0x2d] != 0) s[0x20] = 4;
                            else
                            {
                                s[0x20] = 3;
                                s[0x16] = s[0x13] / 20000 * 20000 - (s[0x13] < 0 ? 20000 : 0) - 20000;
                                s[0x17] = s[0x14];
                                s[0x18] = s[0x15] / 20000 * 20000 - (s[0x15] < 0 ? 20000 : 0);
                            }
                        }
                        break;
                    case 3:
                        Cruise(owner, island, i, a, s, environment);
                        if (s[0x2e] != 0)
                        {
                            if (a[13] == 3) s[0x21] = 0;
                            if (s[0x2e] != 0) s[0x1f] = a[10] / 2;
                        }
                        if (s[0x21] < 1 || s[0x2d] != 0)
                        {
                            s[0x20] = 4;
                            FlyingRideNavigationCore.PlanLoiterWaypoint(island.GetSlot(i), environment.Map, environment);
                            s[0x14] = 14000;
                        }
                        else if (Distance(s, environment) < 5000)
                            FlyingRideNavigationCore.PlanLoiterWaypoint(island.GetSlot(i), environment.Map, environment);
                        break;
                    case 4:
                        Cruise(owner, island, i, a, s, environment);
                        if (Distance(s, environment) < 5000)
                        {
                            if (s[0x2d] == 0 || s[0x23] != 0)
                            {
                                s[0x20] = 8;
                                FlyingRideNavigationCore.AdvanceOrbitWaypoint(island, island.GetSlot(i));
                            }
                            else
                            {
                                s[0x20] = 9;
                                s[0x14] = 14000;
                                var map = environment.Map;
                                if ((Abs32(environment.NextRandom()) & 1) == 0)
                                {
                                    s[0x15] = (Abs32(environment.NextRandom()) * 100) % (map.MaxZ - map.MinZ) + map.MinZ;
                                    s[0x13] = (Abs32(environment.NextRandom()) & 1) == 0 ? map.MinX - 45000 : map.MaxX + 45000;
                                }
                                else
                                {
                                    s[0x13] = (Abs32(environment.NextRandom()) * 100) % (map.MaxX - map.MinX) + map.MinX;
                                    s[0x15] = (Abs32(environment.NextRandom()) & 1) == 0 ? map.MinZ - 45000 : map.MaxZ + 45000;
                                }
                                s[0x1f] = a[10] << 1;
                            }
                        }
                        break;
                    case 5:
                        Cruise(owner, island, i, a, s, environment);
                        if (Distance(s, environment) < 5000)
                        {
                            s[0x20] = 6;
                            Approach(a, s, environment, 1, false);
                        }
                        if (s[0x2d] != 0 && s[0x23] == 0)
                        {
                            s[0x20] = 4;
                            s[0x14] = 14000;
                            a[11] = 0;
                        }
                        break;
                    case 6:
                        Cruise(owner, island, i, a, s, environment);
                        if (Distance(s, environment) < 5000)
                        {
                            s[0x20] = 7;
                            s[0x1f] = a[0x13] == 0 ? a[10] : a[10] / 2;
                            s[0x13] = a[5]; s[0x14] = a[6]; s[0x15] = a[7];
                        }
                        break;
                    case 7:
                        if (a[6] < s[2])
                        {
                            environment.SetAnimation(owner, island, i, 6, 0, 0);
                            Resource(a, s, environment, s[0x2e] == 0 ? 30 : 60);
                        }
                        else
                        {
                            s[2] = a[6];
                            s[0x20] = 1;
                            a[15] = 1;
                            s[6] = 0; s[0x1f] = 0; s[0x1d] = 0;
                            if (s[0x23] > 0) s[0x23] = -s[0x23];
                            environment.SetAnimation(owner, island, i, 3, 0, 0);
                            Resource(a, s, environment, 80);
                        }
                        break;
                    case 8:
                        Cruise(owner, island, i, a, s, environment);
                        if (s[0x23] == 0 && s[0x2d] != 0)
                        {
                            s[0x20] = 4;
                            FlyingRideNavigationCore.AdvanceOrbitWaypoint(island, island.GetSlot(i));
                            s[0x14] = 14000;
                        }
                        if (Distance(s, environment) < 5000)
                            FlyingRideNavigationCore.AdvanceOrbitWaypoint(island, island.GetSlot(i));
                        if (a[11] == 0)
                        {
                            a[11] = 1;
                            if (a[0x11] == 0)
                            {
                                s[0x2f] = environment.AtanScaledTruncated(a[7] - s[3], a[5] - s[1], 0x93f280);
                                s[0x20] = 6;
                                Approach(a, s, environment, 1, true);
                            }
                            else
                            {
                                s[0x2f] = a[0x10];
                                s[0x20] = 5;
                                Approach(a, s, environment, 6, true);
                            }
                        }
                        break;
                    case 9:
                        Cruise(owner, island, i, a, s, environment);
                        if (Distance(s, environment) < 5000)
                        {
                            s[0x20] = 0;
                            environment.RemoveSlot(owner, island, i);
                        }
                        break;
                }
                Integrate(island, i, a, s, environment);
                if (s[0x38] != 0)
                    s[0x38] = environment.MoveResource(s[0x38], s[1] / 300, s[2] / 300, s[3] / 300);
            }
        }
    }

    private static int Abs32(int value) => value < 0 ? unchecked(-value) : value;

    private static void Resource(Cells a, Cells s, IFlyingRideMovementEnvironment e, int amount)
    {
        int resource = e.ResolveResource(a[0x15], 10);
        if (s[0x38] != 0) s[0x38] = e.AdjustResource(s[0x38], resource, amount);
    }

    private static void Approach(Cells a, Cells s, IFlyingRideMovementEnvironment e, int multiplier, bool minimumHeight)
    {
        unchecked
        {
            s[0x13] = a[5] - e.ReadSineTable((s[0x2f] + 0x400) & 0xfff) * a[12] * multiplier / 1024;
            int height = a[6] + 5000;
            s[0x14] = minimumHeight && height < 14000 ? 14000 : height;
            s[0x15] = a[7] - e.ReadSineTable(s[0x2f] & 0xfff) * a[12] * multiplier / 1024;
        }
    }

    private static void Cruise(int owner, FlyingRideIslandState island, int index, Cells a, Cells s, IFlyingRideMovementEnvironment e)
    {
        bool special = s[0x2e] != 0;
        e.SetAnimation(owner, island, index, special ? 9 : 5, 0, 1);
        Resource(a, s, e, special ? 60 : 30);
    }

    private static int Distance(Cells s, IFlyingRideMovementEnvironment e)
    {
        unchecked
        {
            int x = (s[1] - s[0x13]) / 32, z = (s[3] - s[0x15]) / 32;
            return e.SqrtTruncated(x * x + z * z) * 32;
        }
    }

    // 006b3743-006b3931: higher-index slots only, including slots not yet ticked.
    private static void AvoidPairs(FlyingRideIslandState island, int index, Cells a, Cells s, IFlyingRideMovementEnvironment e)
    {
        unchecked
        {
            for (int j = index + 1; j < FlyingRideIslandState.SlotCount; j++)
            {
                var other = new Cells(island, 0x5c + j * 0xe4);
                if (other[0x20] is 0 or 1) continue;
                int x = (s[1] - other[1]) / 32, z = (s[3] - other[3]) / 32;
                int horizontal = e.SqrtTruncated(x * x + z * z) * 32;
                if (horizontal < a[8] * 15000 / 1024 && Abs32(other[2] - s[2]) < a[8] * 3200 / 1024)
                {
                    if (s[0x20] == 7) other[0x1d] += 40;
                    else if (other[0x20] == 7) s[0x1d] += 40;
                    else
                    {
                        if (other[0x1e] < s[0x1e]) other[0x1e] -= other[0x1e] / 16;
                        else s[0x1e] -= s[0x1e] / 16;
                        if (other[2] < s[2]) s[0x1d] += 40;
                        else other[0x1d] += 40;
                    }
                }
                // Recompute all differences after the first avoidance block.
                x = (s[1] - other[1]) / 32;
                int y = (s[2] - other[2]) / 32;
                z = (s[3] - other[3]) / 32;
                if (e.SqrtTruncated(x * x + y * y + z * z) * 32 < a[8] * 3000 / 1024)
                {
                    if (other[2] < s[2]) s[2] += 500;
                    else other[2] += 500;
                    s[6] += 1000;
                    other[6] -= 1000;
                }
            }
        }
    }

    private static void Integrate(FlyingRideIslandState island, int index, Cells a, Cells s, IFlyingRideMovementEnvironment e)
    {
        unchecked
        {
            s[0x1e] = s[0x1e] * (s[0x20] == 1 ? 500 : 900) / 1024;
            s[0x1c] = s[0x1c] * 31 / 32;
            s[0x21]--;
            s[0x1e] += (a[0x14] * s[0x1f] / 10 + s[0x1f]) / 10;
            s[0x19] = e.ReadSineTable((s[4] + 0x400) & 0xfff) * s[0x1e] / 1024;
            s[0x1b] = e.ReadSineTable(s[4] & 0xfff) * s[0x1e] / 1024;
            s[1] += s[0x19]; s[3] += s[0x1b];
            if (s[0x20] == 1)
            {
                if (s[5] > 0) s[5] -= 50;
                return;
            }
            AvoidPairs(island, index, a, s, e);
            int angle = e.AtanScaledTruncated(s[0x15] - s[3], s[0x13] - s[1], 0x93f270);
            int turn = (-angle - s[4]) & 0xfff;
            if (turn >= 0x800) turn -= 0xfff; // 4095, NOT 4096.
            s[0x1c] = (s[0x1c] + turn) / 2;
            s[4] = (s[4] + s[0x1c] / 10) & 0xfff;
            if (s[0x20] == 7)
            {
                if (s[5] < 60) s[5] += 2;
                int d = Distance(s, e);
                if (a[0x13] != 0) d *= 2;
                s[2] = (d + s[2] * 7 - 3000 + a[6]) / 8;
            }
            else
            {
                int delta = s[0x14] - s[2];
                int rate = Math.Clamp(delta / 20, -16, 16);
                s[0x1d] = Math.Clamp(s[0x1d] + rate * (Abs32(delta) <= 10000 ? 1 : 3), -512, 512);
                s[0x1d] = s[0x1d] * 7 / 8;
                s[2] += s[0x1d] * 3;
                s[5] = a[9] * s[0x1d] / 1024;
            }
            int bank = ((-s[0x1c] / 4 - s[0x1c] / 2) * a[9] / 1024) & 0xfff;
            int previous = s[6] & 0xfff;
            int diff = bank - previous;
            if (diff > 2048) bank -= 4096;
            else if (diff < -2048) bank += 4096;
            s[6] = ((previous * 7 + bank) / 8) & 0xfff;
        }
    }
}
