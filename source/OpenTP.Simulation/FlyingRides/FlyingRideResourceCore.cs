using System.Buffers.Binary;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>Borrowed, mutable relocated native image. No allocation/handle ownership is inferred.</summary>
public sealed class FlyingRideResourceImage
{
    public uint BaseAddress { get; }
    public byte[] Bytes { get; }
    public FlyingRideResourceImage(uint baseAddress, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length < 0x20 || (ulong)baseAddress + (ulong)bytes.Length > 0x100000000UL)
            throw new ArgumentOutOfRangeException(nameof(bytes));
        BaseAddress = baseAddress;
        Bytes = bytes;
    }
    public int Offset(uint address, int length)
    {
        if (address < BaseAddress || length < 0 || (ulong)(address - BaseAddress) + (ulong)length > (ulong)Bytes.Length)
            throw new NotSupportedException("Native pointer outside the admitted resource image.");
        return checked((int)(address - BaseAddress));
    }
    public int Read(uint address) => BinaryPrimitives.ReadInt32LittleEndian(Bytes.AsSpan(Offset(address, 4), 4));
    public uint Pointer(uint address) => unchecked((uint)Read(address));
    public void Write(uint address, int value) => BinaryPrimitives.WriteInt32LittleEndian(Bytes.AsSpan(Offset(address, 4), 4), value);
    public byte ReadByte(uint address) => Bytes[Offset(address, 1)];
    public void WriteByte(uint address, byte value) => Bytes[Offset(address, 1)] = value;
    // Relocated capture header: original globals adf07c, adf088, adf080, b8c5b8, b8c5c8.
    public int ModeGate { get => Read(BaseAddress); set => Write(BaseAddress, value); }
    public int Initialized { get => Read(BaseAddress + 4); set => Write(BaseAddress + 4, value); }
    public uint Device { get => Pointer(BaseAddress + 8); set => Write(BaseAddress + 8, unchecked((int)value)); }
    public int TemplateEnabled { get => Read(BaseAddress + 12); set => Write(BaseAddress + 12, value); }
    public uint TemplateHead { get => Pointer(BaseAddress + 16); set => Write(BaseAddress + 16, unchecked((int)value)); }
}

/// <summary>Only remaining sound allocation and OS synchronization are injected. Defaults never succeed silently.</summary>
public abstract class FlyingRideResourceBoundary
{
    public virtual int DispatchPositionedSound(FlyingRideResourceImage image, uint device, int dispatchParameter, ReadOnlyMemory<byte> request)
        => throw new NotImplementedException("00652860 device virtual +08: actual sound allocation required.");
    public virtual void EnterCriticalSection(FlyingRideResourceImage image, uint address)
        => throw new NotImplementedException("0089d590 EnterCriticalSection required.");
    public virtual void LeaveCriticalSection(FlyingRideResourceImage image, uint address)
        => throw new NotImplementedException("0089d590 LeaveCriticalSection required.");
}

/// <summary>Game.exe 00657950/006b0cd0/00652390/00652c40/00652cb0; bounded inactive-stream backend.</summary>
public static class FlyingRideResourceCore
{
    public const uint PositionedSoundRequestVtable = 0x0093ed3c;
    public const uint ReleaseRequestVtable = 0x0093ed5c;
    public const uint BackendVtable = 0x00948c78;
    public const uint ResourceVtable = 0x00948ec8;

    // 006b0cd0: two first-match linked-list walks, not template == sound ID.
    public static int Resolve(FlyingRideResourceImage image, int template, int selector)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.TemplateEnabled == 0) return 0;
        uint head = image.TemplateHead;
        uint source = FindTemplate(image, head, template);
        if (source == 0) return 0;
        uint parent = FindTemplate(image, head, image.Read(source + 0x14));
        if (parent == 0 || selector < 0 || selector >= image.Read(parent + 0x8c)) return 0;
        uint table = image.Pointer(parent + 0x1c);
        return image.Read(unchecked(table + (uint)selector * 4));
    }

    private static uint FindTemplate(FlyingRideResourceImage image, uint head, int key)
    {
        var seen = new HashSet<uint>();
        for (uint node = head; node != 0; node = image.Pointer(node))
        {
            if (!seen.Add(node)) throw new NotSupportedException("Cyclic template registry is outside the admitted domain.");
            if (image.Read(node + 8) == key) return node;
        }
        return 0;
    }

    // 00657950 -> 00402dab -> 00652860. Returned bits belong to the real allocator.
    public static int Create(FlyingRideResourceImage image, int template, int dispatchParameter, int category, int selector, int x, int y, int z, FlyingRideResourceBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(boundary);
        int sound = Resolve(image, template, selector);
        if (sound == 0 || !Enabled(image)) return 0;
        uint device = image.Device;
        image.Offset(device, 8);
        var request = new byte[0x1c];
        void Put(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(offset, 4), value);
        Put(0, (int)PositionedSoundRequestVtable);
        Put(4, category);
        Put(8, sound);
        Put(12, FloatBits(x)); Put(16, FloatBits(y)); Put(20, FloatBits(z));
        Put(24, 0);
        return boundary.DispatchPositionedSound(image, device, dispatchParameter, request);
    }

    // 00652390 -> 0089c860 -> backend +0c -> 0089d380 -> resource +28.
    // Despite the old 'amplitude' description, this is low-byte tagged-channel assignment.
    public static int Adjust(FlyingRideResourceImage image, int handle, int selector, int amount, FlyingRideResourceBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(boundary);
        if (!Enabled(image) || handle == 0) return 0;
        uint registry = Registry(image);
        if (registry == 0) return 0;
        Preflight(image, registry, handle, true);
        uint resource = Lookup(image, registry, handle, boundary);
        if (resource == 0) return 0;
        AdmitResource(image, resource, true);
        for (uint i = 0; i < 4; ++i)
        {
            uint channels = image.Pointer(resource + 0x4c);
            if (image.ReadByte(channels + i) == unchecked((byte)selector))
                image.WriteByte(channels + 4 + i, unchecked((byte)amount));
        }
        // 008a3230 has no effects when +24 == 0, including after a nonzero-channel match.
        return handle;
    }

    // 00652c40 -> 0089c840 -> backend +14 -> 0089d340 -> resource +24.
    public static int Move(FlyingRideResourceImage image, int handle, int x, int y, int z, FlyingRideResourceBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(boundary);
        if (!Enabled(image) || handle == 0) return 0;
        uint registry = Registry(image);
        if (registry == 0) throw new NotSupportedException("Native move dereferences a missing backend registry.");
        Preflight(image, registry, handle, false);
        // Original integer-to-binary32 conversion precedes the registry/lock callbacks.
        int xb = FloatBits(x), yb = FloatBits(y), zb = FloatBits(z);
        uint resource = Lookup(image, registry, handle, boundary);
        if (resource == 0) return 0;
        AdmitResource(image, resource, false);
        image.Write(resource + 0x10, xb);
        image.Write(resource + 0x14, yb);
        image.Write(resource + 0x18, zb);
        return handle; // signed status == 0 at 008a3481, so 0089d365 retains the handle.
    }

    // 00652cb0 request 0093ed5c -> 0089c400 -> backend +18 -> 008a4230.
    // This marks pending release (bit 0x10); it does NOT delete or clear the raw handle.
    public static void Release(FlyingRideResourceImage image, int handle, FlyingRideResourceBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(boundary);
        if (!Enabled(image) || handle == 0) return;
        uint registry = Registry(image);
        if (registry == 0) return;
        Preflight(image, registry, handle, false);
        uint resource = Lookup(image, registry, handle, boundary);
        if (resource == 0) return;
        AdmitResource(image, resource, false);
        image.Write(resource + 0x30, image.Read(resource + 0x30) | 0x10);
    }

    private static int FloatBits(int value) => BitConverter.SingleToInt32Bits((float)value);
    private static bool Enabled(FlyingRideResourceImage image) => image.ModeGate != 0 && image.Initialized != 0;

    private static uint Registry(FlyingRideResourceImage image)
    {
        uint backend = image.Pointer(image.Device + 4);
        if (image.Pointer(backend) != BackendVtable)
            throw new NotSupportedException("Only backend vtable 00948c78 is reconstructed.");
        return image.Pointer(backend + 0x20);
    }

    // 0089d8e0: low ushort is a logical slot, split into linked blocks of 100 x 0x50.
    private static uint Candidate(FlyingRideResourceImage image, uint registry, int handle)
    {
        uint slot = unchecked((uint)handle) & 0xffff;
        uint page = image.Pointer(registry + 0x1c);
        for (uint i = 0; i < slot / 100 && page != 0; ++i) page = image.Pointer(page + 8);
        if (page == 0) return 0;
        uint resource = unchecked(page + 12 + slot % 100 * 0x50);
        return image.Read(resource + 0x2c) == handle ? resource : 0;
    }

    private static void Preflight(FlyingRideResourceImage image, uint registry, int handle, bool channels)
    {
        image.Offset(registry, 0x20);
        uint resource = Candidate(image, registry, handle);
        if (resource != 0) AdmitResource(image, resource, channels);
    }

    private static uint Lookup(FlyingRideResourceImage image, uint registry, int handle, FlyingRideResourceBoundary boundary)
    {
        uint lockAddress = registry + 4;
        boundary.EnterCriticalSection(image, lockAddress);
        uint selected = Candidate(image, registry, handle);
        // The pointer and generation decision precede LeaveCriticalSection. Do not re-resolve after it.
        boundary.LeaveCriticalSection(image, lockAddress);
        return selected;
    }

    private static void AdmitResource(FlyingRideResourceImage image, uint resource, bool channels)
    {
        image.Offset(resource, 0x50);
        if (image.Pointer(resource) != ResourceVtable || image.Read(resource + 0x24) != 0)
            throw new NotSupportedException("Only 00948ec8 resources with no attached +24 stream are admitted.");
        if (channels)
        {
            uint data = image.Pointer(resource + 0x4c);
            if (data == 0) throw new NotSupportedException("0089df10 channel allocation is not reconstructed.");
            image.Offset(data, 8);
        }
    }
}
