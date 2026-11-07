namespace OpenTP.Simulation.FlyingRides;

/// <summary>External native services. Defaults fail explicitly; no fabricated resources.</summary>
public abstract class FlyingRideLifecycleBoundary
{
    public virtual int NextRandom() => throw new NotImplementedException("ParkMap_NextRandom");
    // CreateResource owns DAT_00ae0134 and native fixed arguments (0, context, 0).
    public virtual int CreateResource(int template, FlyingRideVector positionDiv300) => throw new NotImplementedException("00657950");
    // CreateModel owns type-table lookup +0x16, 0043c700, +0x610 and 004c3710
    // with (0x101,0,0,0,0,0,0,-1,0). No native table is fabricated here.
    public virtual int CreateModel(ushort type) => throw new NotImplementedException("0043c700/004c3710");
    public virtual void ConfigureModel(int model, int a, int b, int c) => throw new NotImplementedException("004df610, scale=1f, final=0");
    public virtual int FindModelPart(int model, int category, int ordinal) => throw new NotImplementedException("0049a3d0");
    public virtual void RemoveModelPart(int model, int part) => throw new NotImplementedException("0049a820 via model table entry +8");
    public virtual void FreeIslandImage(FlyingRideIslandState image) => throw new NotImplementedException("007cbb90");
    public virtual void ReleaseResource(int handle) => throw new NotImplementedException("00659300");
    public virtual void ReleaseModel(int handle) => throw new NotImplementedException("004c46f0");
    public virtual void ReleaseTail(int handle) => throw new NotImplementedException("00652cb0");
}

public static class FlyingRideLifecycleCore
{
    /// <summary>006b1f40. Caller supplies the malloc image; unknown bytes are preserved.</summary>
    public static int CreateIsland(FlyingRideIslandTable table, ushort type, int template,
        FlyingRideVector position, int parameter6, int mode, Func<FlyingRideIslandState> allocateImage,
        int minX, int maxX, int minZ, int maxZ, FlyingRideLifecycleBoundary boundary)
    {
        int index = 1;
        while (index < 100 && table[index] is not null) index++;
        if (index == 100) return -1;
        var island = allocateImage();
        table[index] = island;
        if (island is null) throw new NotSupportedException("006b1f40 dereferences null after failed malloc; no recovery is proven.");
        island.Write(0x14, position.X); island.Write(0x18, position.Y);
        island.Write(0x20, 1024); island.Write(0x24, 1024); island.Write(0x1c, position.Z);
        island.Write(0x40, unchecked(1024 - parameter6));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(island.Image.Slice(0x58, 2), type);
        island.Write(0x4c, mode); island.Write(0x54, template);
        island.Write(0, 1); island.Write(4, 1); island.Write(0xc, 0); island.Write(0x10, 300);
        island.Write(0x3c, 0); island.Write(0x44, 0); island.Write(0x2c, 1); island.Write(0x38, 1); island.Write(0x48, 0);
        for (int i = 0; i < 20; i++) island.Write(0xdc + i * 0xe4, 0);
        island.Write(0x28, 300); island.Write(0x50, 5);
        AllocateSlot(island, index, minX, maxX, minZ, maxZ, boundary);
        island.Write(0x30, island.Read(0x4c) == 0 ? 5000 : 2500); island.Write(0x34, 1);
        return index;
    }

    private static int NativeAbs(int value) => unchecked((value ^ (value >> 31)) - (value >> 31));

    /// <summary>006b2080, successful/all-full paths. Bounds are DAT_009d94b8/b4/c0/bc.</summary>
    public static bool AllocateSlot(FlyingRideIslandState island, int islandIndex,
        int minX, int maxX, int minZ, int maxZ, FlyingRideLifecycleBoundary boundary)
    {
        for (int slot = 0; slot < 20; slot++)
        {
            int b = 0x5c + slot * 0xe4;
            if (island.Read(b + 0x80) != 0) continue;
            island.Write(b + 0xe0, 0);
            island.Write(b, islandIndex);
            foreach (int offset in new[] { 0x18, 0x14, 0x74, 0x70, 0x78 }) island.Write(b + offset, 0);
            int random = NativeAbs(boundary.NextRandom());
            int delay = unchecked(random % 100 + island.Read(0x28));
            foreach (int offset in new[] { 0x64, 0x68, 0x6c }) island.Write(b + offset, 0);
            island.Write(b + 0x80, 4);
            foreach (int offset in new[] { 0xb8, 0xb4, 0x8c, 0xc4 }) island.Write(b + offset, 0);
            island.Write(b + 0xc8, 1); island.Write(b + 0xc0, 0);
            island.Write(b + 0x50, 14000); island.Write(b + 0x7c, delay);
            int x, z;
            if ((NativeAbs(boundary.NextRandom()) & 1) == 0)
            {
                z = unchecked(unchecked(NativeAbs(boundary.NextRandom()) * 100) % unchecked(maxZ - minZ) + minZ);
                island.Write(b + 0x54, z);
                x = (NativeAbs(boundary.NextRandom()) & 1) == 0 ? unchecked(minX - 45000) : unchecked(maxX + 45000);
                island.Write(b + 0x4c, x);
            }
            else
            {
                x = unchecked(unchecked(NativeAbs(boundary.NextRandom()) * 100) % unchecked(maxX - minX) + minX);
                island.Write(b + 0x4c, x);
                z = (NativeAbs(boundary.NextRandom()) & 1) == 0 ? unchecked(minZ - 45000) : unchecked(maxZ + 45000);
                island.Write(b + 0x54, z);
            }
            // 006b2206–006b2229: RNG4 may mutate the target; reload the full triple.
            x = island.Read(b + 0x4c);
            int y = island.Read(b + 0x50);
            z = island.Read(b + 0x54);
            island.WriteVector(b + 4, new(x, y, z));
            island.Write(b + 0x84, 0);
            island.WriteVector(b + 0x58, new(unchecked(x - 20000), y, z));
            island.Write(0xc, unchecked(island.Read(0xc) + 1));
            foreach (int offset in new[] { 0xcc, 0xd0, 0xd4 }) island.Write(b + offset, -1);
            // 006b2256–006b22a4: resource arguments come from the copied position.
            island.Write(b + 0xe0, boundary.CreateResource(island.Read(0x54),
                new(island.Read(b + 4) / 300, island.Read(b + 8) / 300, island.Read(b + 0xc) / 300)));
            island.Write(b + 0xd8, NativeAbs(boundary.NextRandom()));
            if (island.Read(0xc) == 1)
            {
                island.Write(b + 0x80, 1);
                island.WriteVector(b + 4, island.Position);
                island.Write(b + 0x7c, 0);
                island.Write(b + 0x10, island.Read(0x40));
                island.Write(0x3c, 1);
            }
            int model = boundary.CreateModel(System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(island.Image.Slice(0x58, 2)));
            island.Write(b + 0xc0, model);
            ConfigureSlotModel(island, slot, 0, 0, 0, boundary);
            int count = 0;
            while (boundary.FindModelPart(island.Read(b + 0xc0), 0x80, unchecked(count + 1)) != -1) count = unchecked(count + 1);
            island.Write(b + 0xdc, count);
            return true;
        }
        return false;
    }

    /// <summary>006b2470. Configure only a nonzero model with a changed raw triple.</summary>
    public static void ConfigureSlotModel(FlyingRideIslandState island, int slot, int a, int b, int c,
        FlyingRideLifecycleBoundary boundary)
    {
        _ = island.GetSlot(slot);
        int start = 0x5c + slot * 0xe4;
        int model = island.Read(start + 0xc0);
        if (model == 0 || (island.Read(start + 0xcc) == a && island.Read(start + 0xd0) == b && island.Read(start + 0xd4) == c)) return;
        boundary.ConfigureModel(model, a, b, c == 0 ? 0 : 1);
        island.Write(start + 0xcc, a); island.Write(start + 0xd0, b); island.Write(start + 0xd4, c);
    }

    /// <summary>006b57b0. Ordered part removal, cleanup of active slots, free then table clear.</summary>
    public static void DestroyIsland(FlyingRideIslandTable table, int index, FlyingRideLifecycleBoundary boundary)
    {
        if (index <= 0 || index >= 100 || table[index] is null) return;
        for (int slot = 0; slot < 20; slot++)
        {
            var island = table[index]!;
            int b = 0x5c + slot * 0xe4;
            if (island.Read(b + 0x80) == 0) continue;
            for (int remaining = NativeAbs(island.Read(b + 0x8c)); remaining != 0; remaining = unchecked(remaining - 1))
            {
                island = table[index]!;
                if (island.Read(b + 0xdc) == 0) continue;
                int ordinal = unchecked(unchecked(island.Read(b + 0xd8) + remaining) % island.Read(b + 0xdc) + 1);
                int model = island.Read(b + 0xc0);
                if (model == 0) continue;
                int part = boundary.FindModelPart(model, 0x80, ordinal);
                if (part != -1) boundary.RemoveModelPart(island.Read(b + 0xc0), part);
            }
            CleanupSlot(table[index]!, slot, boundary);
        }
        boundary.FreeIslandImage(table[index]!);
        table[index] = null;
    }

    /// <summary>Game.exe:006b5000. Deliberately does not reset slot state.</summary>
    public static void CleanupSlot(FlyingRideIslandState island, int slot, FlyingRideLifecycleBoundary boundary)
    {
        _ = island.GetSlot(slot);
        int p = slot * 0xe4;
        int resource = island.Read(p + 0x120);
        if (resource != 0) { boundary.ReleaseResource(resource); island.Write(p + 0x120, 0); }
        island.Write(p + 0x120, 0);
        boundary.ReleaseModel(island.Read(p + 0x11c));
        island.Write(p + 0x11c, 0);
        island.Write(0xc, unchecked(island.Read(0xc) - 1));
        int tail = island.Read(p + 0x13c);
        if (tail != 0) boundary.ReleaseTail(tail);
        island.Write(p + 0x13c, 0);
        island.Write(p + 0x13c, 0);
    }
}
