using System.Numerics;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>Original relocated x86 address space; never a Godot height approximation.</summary>
public interface IFlyingRideTerrainMemory { byte ReadByte(uint address); }

/// <summary>Unported original engine calls. All may mutate the supplied memory image.</summary>
public interface IFlyingRideTerrainServices
{
    ushort ReadCellObjectId(int cellX, int cellZ);
    bool HasOriginOverride(uint objectAddress);
    uint ReadObjectDefinition(uint objectAddress);
    /// <summary>004a8430 ST0 -> original 0086fab0 low EAX, without a binary64 spill.</summary>
    int ReadFallbackHeightTruncated(float x, float z);
    void MissingTrackMesh();
}

public static class FlyingRideTerrainCore
{
    /// <summary>
    /// 00666d20 → 00666be0 → 005d9560. Returns the object slot only. The native
    /// helper also rewrites its private coordinate copies after walking the chain.
    /// Use as IFlyingRideTerrainServices.ReadCellObjectId with a bound map image.
    /// </summary>
    public static ushort ReadCellObjectId(int cellX, int cellZ, IFlyingRideTerrainMemory memory)
    {
        unchecked
        {
            int row = (int)U32(memory, 0xa025d4);
            if (row != 0)
            {
                int start = (int)U32(memory, 0xa025d0);
                if (start != 0 && cellX >= start - 1 && cellX <= (int)U32(memory, 0xa025d8) + 1 && cellZ == row)
                    return U16(memory, U32(memory, 0xaa1484) + 0x1eab66);
            }
            if ((uint)cellX >= 128 || (uint)cellZ >= 128) return 0;
            uint first = U32(memory, 0xaa1484) + 0x418;
            uint cell = first + (uint)(cellZ * 128 + cellX + 1) * 0x48;
            if (U32(memory, cell + 8) is not (4 or 9 or 10) && U32(memory, cell + 0x24) == 0) return 0;
            uint root = first + U16(memory, cell + 0x10) * 0x48u;
            ushort slot = U16(memory, root + 0x28);
            for (int count = 0; slot != 0; count++)
            {
                if (count == ushort.MaxValue) throw new InvalidDataException("Cyclic object list in flying ride map");
                uint obj = U32(memory, 0xaa18b0 + slot * 20u);
                if (obj == 0) throw new InvalidDataException("Unbound object in flying ride map");
                if (memory.ReadByte(obj + 2) == 3) return slot;
                slot = U16(memory, obj + 0xa);
            }
            return 0;
        }
    }

    /// <summary>006b4df0..006b4f80; signed DWORD wrapping, 99 presence-only entries.</summary>
    public static int GetDistanceCost(int x, int z, IFlyingRideTerrainMemory memory,
        IFlyingRideTerrainServices services, FlyingRideNumericAdmission admission)
    {
        _ = Precision(admission);
        unchecked
        {
            int maxX = (int)U32(memory, 0x9d94b4);
            if (x >= maxX + 20000 || z >= (int)U32(memory, 0x9d94bc) + 20000 ||
                x < (int)U32(memory, 0x9d94b8) - 20000 || z < (int)U32(memory, 0x9d94c0) - 20000) return 100000;
            for (uint a = 0xb8ec28; a < 0xb8edb4; a += 4)
            {
                uint island = U32(memory, a);
                if (island == 0) continue;
                int dx = (x - (int)U32(memory, island + 0x14)) / 32;
                int dz = (z - (int)U32(memory, island + 0x1c)) / 32;
                int square = dx * dx + dz * dz;
                if ((FlyingRideNumericCore.SqrtTruncated(square) << 5) < 10000) return 30000;
            }
            if (x >= (int)U32(memory, 0x9d94b4) || z >= (int)U32(memory, 0x9d94bc) ||
                x < (int)U32(memory, 0x9d94b8) || z < (int)U32(memory, 0x9d94c0)) return 0;
            int cellX = x / 3000, cellZ = z / 3000;
            if (cellX < 0) cellX = 0;
            if (cellZ < 0) cellZ = 0;
            int countX = (int)U32(memory, 0xa2abe4), countZ = (int)U32(memory, 0xa2ac44);
            if (cellX >= countX) cellX = countX - 1;
            if (cellZ >= countZ) cellZ = countZ - 1;
            return ReadTerrainHeightTruncated(cellX, cellZ, memory, services, admission) * 300;
        }
    }
    public static int ReadTerrainHeightTruncated(int cellX, int cellZ,
        IFlyingRideTerrainMemory memory, IFlyingRideTerrainServices services,
        FlyingRideNumericAdmission admission)
    {
        int precision = Precision(admission);
        unchecked
        {
            uint map = U32(memory, 0xaa1484);
            uint cell = (uint)(cellZ * 128 + 1 + cellX) & 65535;
            uint entry = map + 0x120438 + cell * 40;
            uint type = U32(memory, entry + 8);
            if (type is 12 or 17)
            {
                ushort link = U16(memory, entry + 0x10);
                if (link == 0) { services.MissingTrackMesh(); entry = 0; }
                else entry = U32(memory, 0xaa1484) + 0x120438 + (uint)link * 40;
            }
            uint ownerId = entry == 0 ? 0 : U32(memory, entry + 4);
            bool originOverride = false;
            int offsetX = 0, offsetZ = 0;
            if (ownerId == 0)
            {
                ushort objectId = services.ReadCellObjectId(cellX, cellZ);
                if (objectId != 0)
                {
                    uint obj = U32(memory, 0xaa18b0 + (uint)objectId * 20);
                    if (obj != 0 && memory.ReadByte(obj + 2) == 3)
                    {
                        originOverride = services.HasOriginOverride(obj);
                        ownerId = U32(memory, obj + 0x28); // retained object, read AFTER callback
                    }
                }
                if (originOverride)
                {
                    objectId = services.ReadCellObjectId(cellX, cellZ); // deliberately queried twice
                    uint obj = U32(memory, 0xaa18b0 + (uint)objectId * 20);
                    ushort encoded = (ushort)((memory.ReadByte(obj + 7) << 7) + memory.ReadByte(obj + 5) + 1);
                    uint definition = services.ReadObjectDefinition(obj);
                    offsetX = ((encoded - 1) & 127) - (int)U32(memory, definition + 0x34);
                    definition = services.ReadObjectDefinition(obj); // second call is observable
                    offsetZ = (int)((uint)(encoded - 1) >> 7) - (int)U32(memory, definition + 0x38);
                }
            }
            uint owner = ownerId == 0 ? 0 : U32(memory, 0xa327a4 + ownerId * 4);
            uint grid = owner == 0 ? 0 : U32(memory, owner + 0xcc);
            if (grid == 0)
            {
                Number ten = Float(memory, 0x93a238);
                float x = Number.Multiply(new(cellX, 0), ten, precision).StoreSingle().ToSingle();
                float z = Number.Multiply(new(cellZ, 0), ten, precision).StoreSingle().ToSingle();
                return services.ReadFallbackHeightTruncated(x, z);
            }
            return ReadSurface(cellX, cellZ, owner, grid, originOverride, offsetX, offsetZ, memory, precision);
        }
    }

    private static int Precision(FlyingRideNumericAdmission admission) => admission switch
    {
        FlyingRideNumericAdmission.MaskedExceptionsPrecision53 => 53,
        FlyingRideNumericAdmission.MaskedExceptionsPrecision64 => 64,
        _ => throw new ArgumentOutOfRangeException(nameof(admission), "Only masked nearest-even PC53/PC64 results are admitted")
    };

    private static uint U32(IFlyingRideTerrainMemory m, uint a) =>
        (uint)(m.ReadByte(a) | m.ReadByte(unchecked(a + 1)) << 8 | m.ReadByte(unchecked(a + 2)) << 16 | m.ReadByte(unchecked(a + 3)) << 24);
    private static ushort U16(IFlyingRideTerrainMemory m, uint a) => (ushort)(m.ReadByte(a) | m.ReadByte(unchecked(a + 1)) << 8);
    private static Number Float(IFlyingRideTerrainMemory m, uint a) => Number.FromBits(U32(m, a));

    private static int ReadSurface(int cellX, int cellZ, uint owner, uint grid, bool originOverride,
        int offsetX, int offsetZ, IFlyingRideTerrainMemory m, int p)
    {
        unchecked
        {
            uint wrapper = U32(m, owner + 8);
            uint descriptor = U32(m, wrapper + 4);
            uint triple = U32(m, descriptor + 0x78) + 0x10;
            Number ten = Float(m, 0x93a238);
            Number x = Number.Multiply(new(cellX, 0), ten, p).StoreSingle();
            Number z = Number.Multiply(new(cellZ, 0), ten, p).StoreSingle();
            Number subtractX = originOverride ? Number.Multiply(new(offsetX, 0), ten, p) : Float(m, triple + 0x30);
            Number subtractZ = originOverride ? Number.Multiply(new(offsetZ, 0), ten, p) : Float(m, triple + 0x38);
            x = Number.Add(x, -subtractX, p).StoreSingle();
            z = Number.Add(z, -subtractZ, p);
            uint rotation = U32(m, wrapper + 0x10);
            if (rotation == 90) { Number oldX = x; x = Number.Add(-z, -ten, p).StoreSingle(); z = oldX; }
            else if (rotation == 180) { x = Number.Add(-x, -ten, p).StoreSingle(); z = Number.Add(-z, -ten, p); }
            else if (rotation == 270) { Number oldX = x; x = z.StoreSingle(); z = Number.Add(-oldX, -ten, p); }
            int row = Number.Multiply(z, Float(m, 0x93afc8), p).LowEax();
            int stride = U16(m, grid + 8);
            int column = Number.Multiply(x, Float(m, 0x93aa74), p).LowEax();
            uint pixel = U32(m, grid + 0x10) + (uint)(column - row * stride);
            Number scaled = Number.Multiply(new(m.ReadByte(pixel), 0), Float(m, 0x93afc4), p);
            return Number.Add(scaled, Float(m, triple + 0x34), p).LowEax();
        }
    }

    // Exact dyadics. Every original arithmetic instruction rounds to the admitted
    // x87 precision; FSTP DWORD rounds independently to binary32, nearest-even.
    // All finite operands originate in signed DWORD / binary32. Products stay
    // comfortably inside extended exponent range; no host binary64 arithmetic.
    // Nonfinite values are conversion-equivalent here: each reaches FISTP (masked
    // integer indefinite, low EAX zero) before any further floating arithmetic.
    private readonly record struct Number(BigInteger Coefficient, int Exponent, bool Nonfinite = false)
    {
        public static Number FromBits(uint bits)
        {
            int e = (int)((bits >> 23) & 255); uint fraction = bits & 0x7fffff;
            if (e == 255) return new(0, 0, true);
            BigInteger c = e == 0 ? fraction : fraction | 0x800000;
            if ((bits & 0x80000000) != 0) c = -c;
            return new(c, e == 0 ? -149 : e - 150);
        }
        public static Number operator -(Number n) => n with { Coefficient = -n.Coefficient };
        public static Number Multiply(Number a, Number b, int p) =>
            new Number(a.Coefficient * b.Coefficient, a.Exponent + b.Exponent, a.Nonfinite || b.Nonfinite).Round(p);
        public static Number Add(Number a, Number b, int p)
        {
            if (a.Nonfinite || b.Nonfinite) return new(0, 0, true);
            int e = Math.Min(a.Exponent, b.Exponent);
            return new Number((a.Coefficient << (a.Exponent - e)) + (b.Coefficient << (b.Exponent - e)), e).Round(p);
        }
        private Number Round(int precision, int minExponent = int.MinValue)
        {
            if (Nonfinite || Coefficient.IsZero) return this;
            BigInteger abs = BigInteger.Abs(Coefficient);
            int shift = Math.Max(0, checked((int)abs.GetBitLength()) - precision);
            if (minExponent != int.MinValue) shift = Math.Max(shift, minExponent - Exponent);
            if (shift <= 0) return this;
            BigInteger quotient = abs >> shift;
            BigInteger remainder = abs - (quotient << shift);
            BigInteger half = BigInteger.One << (shift - 1);
            if (remainder > half || (remainder == half && !quotient.IsEven)) quotient++;
            return new(Coefficient.Sign < 0 ? -quotient : quotient, Exponent + shift);
        }
        public Number StoreSingle()
        {
            Number n = Round(24, -149);
            if (!n.Coefficient.IsZero && n.Exponent + BigInteger.Abs(n.Coefficient).GetBitLength() > 128) return new(0, 0, true);
            return n;
        }
        public float ToSingle() => Nonfinite ? float.NaN : (float)Math.ScaleB((double)Coefficient, Exponent);
        public int LowEax()
        {
            if (Nonfinite) return 0;
            BigInteger abs = BigInteger.Abs(Coefficient);
            BigInteger integer = Exponent >= 0 ? abs << Exponent : abs >> -Exponent;
            if (Coefficient.Sign < 0) integer = -integer;
            if (integer < long.MinValue || integer > long.MaxValue) return 0;
            return unchecked((int)(uint)(integer & uint.MaxValue));
        }
    }
}
