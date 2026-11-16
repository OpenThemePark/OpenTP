using System.Buffers.Binary;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>Explicit native-addressed data image. No registry, asset or script files are fabricated.</summary>
public sealed class FlyingRideScriptTickMemory(byte[] image)
{
    public byte[] Image { get; } = image ?? throw new ArgumentNullException(nameof(image));
    private readonly Func<uint, byte>? read8;
    private readonly Action<uint, byte>? write8;
    private readonly Func<uint, int, uint>? readScalar;
    private readonly Action<uint, int, uint>? writeScalar;

    /// <summary>Width-aware access for atomic registry cells. Accessors own admission.</summary>
    public FlyingRideScriptTickMemory(byte[] image, Func<uint, int, uint> read,
        Action<uint, int, uint> write) : this(image)
    {
        readScalar = read ?? throw new ArgumentNullException(nameof(read));
        writeScalar = write ?? throw new ArgumentNullException(nameof(write));
    }

    /// <summary>Live native-address view; Image remains the caller's backing image.
    /// The accessors own address admission. No snapshots or copy-back are performed.</summary>
    public FlyingRideScriptTickMemory(byte[] image, Func<uint, byte> read8, Action<uint, byte> write8) : this(image)
    {
        this.read8 = read8 ?? throw new ArgumentNullException(nameof(read8));
        this.write8 = write8 ?? throw new ArgumentNullException(nameof(write8));
    }
    private Span<byte> Cell(uint address, int count)
    {
        if (address == 0 || (ulong)address + (uint)count > (ulong)Image.Length)
            throw new NotSupportedException($"Unadmitted native data address {address:x8}");
        return Image.AsSpan(checked((int)address), count);
    }
    public byte Read8(uint address) => readScalar is not null ? (byte)readScalar(address, 1) : read8 is null ? Cell(address, 1)[0] : read8(address);
    public ushort Read16(uint address) => readScalar is not null ? (ushort)readScalar(address, 2) : read8 is null
        ? BinaryPrimitives.ReadUInt16LittleEndian(Cell(address, 2))
        : (ushort)(Read8(address) | Read8(checked(address + 1)) << 8);
    public uint Read32(uint address) => readScalar is not null ? readScalar(address, 4) : read8 is null
        ? BinaryPrimitives.ReadUInt32LittleEndian(Cell(address, 4))
        : (uint)(Read16(address) | (uint)Read16(checked(address + 2)) << 16);
    public void Write16(uint address, ushort value)
    {
        if (writeScalar is not null) writeScalar(address, 2, value);
        else if (write8 is null) BinaryPrimitives.WriteUInt16LittleEndian(Cell(address, 2), value);
        else { write8(address, (byte)value); write8(checked(address + 1), (byte)(value >> 8)); }
    }
    public void Write32(uint address, uint value)
    {
        if (writeScalar is not null) writeScalar(address, 4, value);
        else if (write8 is null) BinaryPrimitives.WriteUInt32LittleEndian(Cell(address, 4), value);
        else { Write16(address, (ushort)value); Write16(checked(address + 2), (ushort)(value >> 16)); }
    }
}

/// <summary>Bounded, disconnected port of Game.exe:006a6cf0. See flyingride-script-tick.md.</summary>
public static class FlyingRideScriptTickCore
{
    /// <summary>Each callback is mandatory when reached; argument words retain native bit patterns.</summary>
    public delegate void Boundary(uint nativeAddress, uint[] arguments);

    public static uint Tick(FlyingRideScriptTickMemory memory, Boundary boundary, bool admitStartupPc53 = false)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(boundary);
        if (memory.Read32(0xb8c5b8) == 0) return memory.Read32(0xb8c5cc);
        uint context = memory.Read32(0xb8c5c8);
        memory.Write32(0xb8c5bc, unchecked(memory.Read32(0xb8c5bc) + 1));
        while (context != 0)
        {
            if (memory.Read32(context + 0xec) == 0)
            {
                if (memory.Read8(context + 0xb8) != 0 || Stagger(memory, context))
                {
                    if (memory.Read32(context + 0x18) != 0)
                    {
                        memory.Write32(0xb8c5b4, 0);
                        memory.Write32(context + 0x98, memory.Read32(context + 0x94));
                        while (Signed(memory.Read32(context + 0x98)) > 0 && Signed(memory.Read32(context + 0x3c)) >= 0)
                        {
                            boundary(0x6a73a0, [context]);
                            if (memory.Read32(0xb8c5b4) == 0)
                                memory.Write32(context + 0x98, unchecked(memory.Read32(context + 0x98) - 1));
                        }
                    }
                    uint asset = memory.Read32(context + 0xc8);
                    if (asset != 0)
                    {
                        if (!admitStartupPc53)
                            throw new NotSupportedException("006a6db8 requires explicit original PC53/nearest startup numerical admission");
                        // FILD; FMUL float; FADD float; FIMUL; FMUL float; FSTP float.
                        // PC53/startup admission: never collapse to single precision or an FMA.
                        double value = Short(memory.Read16(context + 0xc0));
                        int multiplier = Short(memory.Read16(context + 0xe4));
                        uint resource = memory.Read32(unchecked(0xa327a4 + asset * 4));
                        value *= Float(memory.Read32(0x93ad04));
                        value += Float(memory.Read32(0x93aa78));
                        value *= multiplier;
                        value *= Float(memory.Read32(0x93abe8));
                        boundary(0x4e0a70, [resource, BitConverter.SingleToUInt32Bits((float)value)]);
                    }
                    uint owner = memory.Read32(context + 0x9c);
                    if (owner != 0)
                    {
                        if (Signed(memory.Read32(context + 0x8c)) > 3)
                        {
                            uint speed = unchecked(memory.Read32(memory.Read32(context + 0x1c) + 12) * 1000);
                            boundary(0x6b5e60, [owner, speed]);
                            WriteSpeed(memory, owner, speed);
                        }
                        // This index and signed short reload AFTER the first callee.
                        owner = memory.Read32(context + 0x9c);
                        uint control = unchecked((uint)Short(memory.Read16(context + 0xc0)));
                        boundary(0x6b5ee0, [owner, control]);
                        uint target = ResolveOwner(memory, owner);
                        if (target != 0) memory.Write32(target + 0x50, unchecked((uint)(Signed(control) / 10)));
                    }
                    uint service = memory.Read32(context + 0xe0);
                    if (service != 0)
                        boundary(0x47c690, [service, unchecked((uint)Short(memory.Read16(context + 0xc0)))]);
                    uint entitySlot = memory.Read16(context + 0xac);
                    if (entitySlot != 0)
                    {
                        uint entity = memory.Read32(0xaa18b0 + entitySlot * 20);
                        if (entity != 0)
                        {
                            uint controller = memory.Read32(entity + 0x30);
                            if (controller != 0)
                                boundary(0x694370, [controller, unchecked((uint)Short(memory.Read16(context + 0xc0)))]);
                        }
                    }
                    uint linkedId = memory.Read32(context + 12);
                    if (linkedId != 0)
                    {
                        uint linked = memory.Read32(0xb8c5b8) == 0 ? 0 : memory.Read32(0xb8c5c8);
                        while (linked != 0 && memory.Read32(linked + 8) != linkedId) linked = memory.Read32(linked);
                        if (linked == 0) throw new NotSupportedException("006a6eaa requires a valid linked context; native would write through null");
                        memory.Write16(linked + 0xc0, memory.Read16(context + 0xc0));
                    }
                }
                uint effect = memory.Read32(context + 0xb0);
                while (effect != 0)
                {
                    if (Signed(memory.Read32(effect + 0x10)) >= 0)
                    {
                        uint type = memory.Read32(effect + 8);
                        if (type is 1 or 2)
                            throw new NotSupportedException($"Effect type {type}: 00659270/006a7230/00659110 and x87 conversion admission not implemented");
                        if (type is >= 3 and <= 10 && Stagger(memory, context))
                        {
                            uint asset = memory.Read32(context + 0xc8);
                            uint resource = memory.Read32(unchecked(0xa327a4 + asset * 4));
                            uint model = memory.Read32(resource + 8);
                            uint parts = memory.Read32(memory.Read32(model + 0x28) + 4);
                            uint part = memory.Read32(unchecked(parts + memory.Read32(effect + 0x14) * 20 + 4));
                            uint x = 0, y = 0, z = memory.Read32(0x93a038);
                            if (part != 0)
                            {
                                x = memory.Read32(part + 0x30); y = memory.Read32(part + 0x34); z = memory.Read32(part + 0x38);
                            }
                            uint tz = TruncatePosition(z), ty = TruncatePosition(y), tx = TruncatePosition(x);
                            boundary(0x652c40, [memory.Read32(effect + 12), tx, ty, tz]);
                        }
                    }
                    // Not cached before callback: native 006a70ba reloads node.next.
                    effect = memory.Read32(effect);
                }
            }
            if (Signed(memory.Read32(context + 0x3c)) < 0)
            {
                uint id = memory.Read32(context + 8);
                uint next = memory.Read32(context); // Retained across destruction (006a70ce).
                boundary(0x6af510, [id, 0]);
                context = next;
            }
            else context = memory.Read32(context);
        }
        return memory.Read32(0xb8c5cc);
    }

    private static int Signed(uint value) => unchecked((int)value);
    private static int Short(ushort value) => unchecked((short)value);
    private static float Float(uint bits) => BitConverter.UInt32BitsToSingle(bits);
    private static bool Stagger(FlyingRideScriptTickMemory memory, uint context) =>
        ((memory.Read32(context + 8) ^ memory.Read32(0xb8c5bc)) & 7) == 0;
    private static uint ResolveOwner(FlyingRideScriptTickMemory memory, uint index) =>
        Signed(index) > 0 && Signed(index) < 100 ? memory.Read32(0xb8ec24 + index * 4) : 0;
    private static void WriteSpeed(FlyingRideScriptTickMemory memory, uint index, uint value)
    {
        uint owner = ResolveOwner(memory, index);
        if (owner == 0) return;
        int speed = Signed(value) / 64;
        memory.Write32(owner + 0x10, unchecked((uint)speed));
        for (uint offset = 0; offset < 0x11d0; offset += 0xe4)
        {
            uint cell = memory.Read32(0xb8ec24 + index * 4) + offset + 0xe0;
            if (Signed(memory.Read32(cell)) > speed) memory.Write32(cell, unchecked((uint)speed));
        }
    }
    private static uint TruncatePosition(uint bits)
    {
        double value = Float(bits);
        if (!double.IsFinite(value) || value < int.MinValue || value >= 2147483648d)
            throw new NotSupportedException("006a7094 __ftol position outside admitted signed-int32 domain");
        return unchecked((uint)(int)value);
    }
}
