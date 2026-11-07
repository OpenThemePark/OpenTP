namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Declared engine calls, not substitutes for asset/entity implementations.
/// Asset arguments are raw DAT_00a327a4 indices, resolved by the host adapter.
/// ResolveAttachment is 0049a3d0; Attach/Detach are 0049a700/0049a820.
/// </summary>
public interface IFlyingRideTourEnvironment
{
    int NextRandom();
    int ResolveAttachment(int asset, int category, int ordinal);
    void Attach(int asset, int attachment, int payload);
    void Detach(int asset, int attachment);
    void ReleaseResource(int handle);
    int CreateResource(int type, int x, int y, int z, int flags);
    void TransitionSlot(int islandIndex, int slot, int state, int a, int b);
    void PlayModeSound(int x, int y, int z);
}

/// <summary>Executable-backed TOUR queue/control operations; no implicit engine defaults.</summary>
public static class FlyingRideTourCore
{
    private static FlyingRideIslandState? Find(FlyingRideIslandTable table, int index) =>
        index > 0 && index < FlyingRideIslandTable.Capacity ? table[index] : null;

    private static int FindIdle(FlyingRideIslandState island)
    {
        for (int i = 0; i < 20; i++)
            if (island.Read(0xdc + i * 0xe4) == 1) return i;
        return -1;
    }

    // IDIV traps on INT_MIN/-1 even if only its remainder is subsequently used.
    private static int Remainder(int value, int divisor)
    {
        if (value == int.MinValue && divisor == -1) throw new OverflowException("Original x86 IDIV quotient overflow");
        return value % divisor;
    }

    /// <summary>006b5d20: first state-1 slot, positive phase; no invented capacity limit.</summary>
    public static int Push(FlyingRideIslandTable table, int index, int payload, IFlyingRideTourEnvironment engine)
    {
        var island = Find(table, index);
        if (island is null) return 0;
        int slot = FindIdle(island);
        if (slot < 0) return 0;
        int delta = slot * 0xe4;
        int cursor = island.Read(delta + 0xe8);
        if (cursor < 0) return 0;
        island.Write(unchecked(0xec + delta + cursor * 4), payload);
        table[index]!.Write(delta + 0xe8, unchecked(table[index]!.Read(delta + 0xe8) + 1));
        island = table[index]!;
        int modulus = island.Read(delta + 0x138);
        if (modulus != 0)
        {
            int ordinal = unchecked(Remainder(unchecked(island.Read(delta + 0xe8) + island.Read(delta + 0x134)), modulus) + 1);
            int asset = island.Read(delta + 0x11c);
            if (asset != 0)
            {
                int attachment = engine.ResolveAttachment(asset, 0x80, ordinal);
                if (attachment != -1) engine.Attach(island.Read(delta + 0x11c), attachment, payload);
            }
        }
        table[index]!.Write(0x48, unchecked(table[index]!.Read(0x48) + 1));
        return 1;
    }

    /// <summary>006b5a80: first state-1 slot, negative phase, LIFO payload return.</summary>
    public static int Pop(FlyingRideIslandTable table, int index, IFlyingRideTourEnvironment engine)
    {
        var island = Find(table, index);
        if (island is null) return 0;
        int slot = FindIdle(island);
        if (slot < 0) return 0;
        int delta = slot * 0xe4;
        int cursor = island.Read(delta + 0xe8);
        if (cursor >= 0) return 0;
        int modulus = island.Read(delta + 0x138);
        if (modulus != 0)
        {
            int numerator = unchecked(island.Read(delta + 0x134) - cursor);
            int ordinal = unchecked(Remainder(numerator, modulus) + 1);
            int asset = island.Read(delta + 0x11c);
            if (asset != 0)
            {
                int attachment = engine.ResolveAttachment(asset, 0x80, ordinal);
                if (attachment != -1) engine.Detach(island.Read(delta + 0x11c), attachment);
            }
        }
        table[index]!.Write(delta + 0xe8, unchecked(table[index]!.Read(delta + 0xe8) + 1));
        table[index]!.Write(0x48, unchecked(table[index]!.Read(0x48) - 1));
        return table[index]!.Read(unchecked(0xec + delta - table[index]!.Read(delta + 0xe8) * 4));
    }

    /// <summary>006b5bc0: first positive queue cursor, regardless of slot state.</summary>
    public static int Remove(FlyingRideIslandTable table, int index, IFlyingRideTourEnvironment engine)
    {
        var island = Find(table, index);
        if (island is null) return 0;
        int slot = 0;
        while (slot < 20 && island.Read(0xe8 + slot * 0xe4) <= 0) slot++;
        if (slot == 20) return 0;
        int delta = slot * 0xe4;
        int modulus = island.Read(delta + 0x138);
        if (modulus != 0)
        {
            int cursor = island.Read(delta + 0xe8);
            int absolute = cursor < 0 ? unchecked(-cursor) : cursor;
            int ordinal = unchecked(Remainder(unchecked(absolute + island.Read(delta + 0x134)), modulus) + 1);
            int asset = island.Read(delta + 0x11c);
            if (asset != 0)
            {
                int attachment = engine.ResolveAttachment(asset, 0x80, ordinal);
                if (attachment != -1) engine.Detach(island.Read(delta + 0x11c), attachment);
            }
        }
        int value = table[index]!.Read(delta + 0xe8);
        table[index]!.Write(delta + 0xe8, unchecked(value < 1 ? value + 1 : value - 1));
        table[index]!.Write(0x48, unchecked(table[index]!.Read(0x48) - 1));
        value = table[index]!.Read(delta + 0xe8);
        int remaining = value < 0 ? unchecked(-value) : value;
        return table[index]!.Read(unchecked(0xec + delta + remaining * 4));
    }

    /// <summary>006b5ff0: mode storage and ordered engine boundaries, including mode-4 drain.</summary>
    public static void SetMode(FlyingRideIslandTable table, int index, int mode, IFlyingRideTourEnvironment engine)
    {
        var island = Find(table, index);
        if (island is null || mode == island.Read(0x34)) return;
        island.Write(0x34, mode);
        switch (mode)
        {
            case 1:
                island.Write(0, island.Read(4));
                if (island.Read(0x114) != 0)
                {
                    engine.TransitionSlot(index, 0, 10, 0, 0);
                    island.Write(0x114, 0);
                    var point = island.GetSlot(0).Position;
                    engine.PlayModeSound(point.X / 300, point.Y / 300, point.Z / 300);
                }
                if (island.Read(0xd8) != 0)
                {
                    int random = engine.NextRandom();
                    int absolute = random < 0 ? unchecked(-random) : random;
                    island.Write(0xd8, unchecked(absolute % 100 + island.Read(0x28)));
                }
                if (island.Read(0x120) != 0)
                {
                    engine.ReleaseResource(island.Read(0x120));
                    island.Write(0x120, 0);
                }
                break;
            case 2:
                island.Write(0, island.Read(4));
                if (island.Read(0x120) != 0) engine.ReleaseResource(island.Read(0x120));
                var position = island.GetSlot(0).Position;
                island.Write(0x120, engine.CreateResource(0x27, position.X, position.Y, position.Z, 0));
                break;
            case 3:
            case 4:
                island.Write(0x114, 1);
                island.Write(0xe0, 0);
                if (island.Read(0x120) != 0) engine.ReleaseResource(island.Read(0x120));
                position = island.GetSlot(0).Position;
                island.Write(0x120, engine.CreateResource(0x28,
                    unchecked(position.X << 10) / 300,
                    unchecked(position.Y << 10) / 300,
                    unchecked(position.Z << 10) / 300, 0));
                if (mode == 4)
                {
                    while (Remove(table, index, engine) != 0) { }
                    island.Write(0, 1);
                }
                break;
        }
    }

    /// <summary>006b63c0: consume completion only if active/queue/multiple-owner gate permits.</summary>
    public static int ConsumeCompletion(FlyingRideIslandTable table, int index)
    {
        var island = Find(table, index);
        if (island is null) return 0;
        if (island.Read(0x38) == 0 && island.Read(0x48) == 0 && island.Read(0xc) <= 1) return 0;
        if (island.Read(0x3c) == 0) return 0;
        island.Write(0x3c, 0);
        return 1;
    }

    /// <summary>006b5f30: active control; disabling in mode 3 is a no-op.</summary>
    public static void SetActive(FlyingRideIslandTable table, int index, int active)
    {
        var island = Find(table, index);
        if (island is null) return;
        if (active != 0)
        {
            island.Write(0x38, 1);
            island.Write(0, island.Read(4));
            return;
        }
        if (island.Read(0x34) == 3) return;
        island.Write(0, 1);
        for (int i = 0; i < 20; i++)
        {
            int delta = i * 0xe4;
            int state = island.Read(delta + 0xdc);
            if (state != 0) island.Write(delta + 0xe0, 0);
            int cursor = island.Read(delta + 0xe8);
            if (state == 1 && cursor > 0) island.Write(delta + 0xe8, unchecked(-cursor));
            island.Write(0x38, 0);
        }
    }
}
