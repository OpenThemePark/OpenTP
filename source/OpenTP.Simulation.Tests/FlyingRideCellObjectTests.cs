using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideCellObjectTests
{
    // tools/native_flyingride_science_owners.py replays all 35 original cells.
    // These are just the relevant fields, with pointers relocated to fixture storage.
    private const uint Map = 0x2000000, Station = 0x2400000, Other = 0x2402000;
    private static uint Cell(int x, int z) => Map + 0x418 + (uint)(128 * z + x + 1) * 72;
    private sealed class Image : IFlyingRideTerrainMemory
    {
        private readonly Dictionary<uint, byte> bytes = [];
        public void Put(uint address, uint value, int size = 4)
        {
            for (int i = 0; i < size; i++) bytes[address + (uint)i] = unchecked((byte)(value >> (8 * i)));
        }
        public byte ReadByte(uint address) => bytes[address];
        public int Slot(int x, int z) => FlyingRideTerrainCore.ReadCellObjectId(x, z, this);
    }

    private static Image Science()
    {
        var m = new Image();
        m.Put(0xaa1484, Map);
        m.Put(0xa025d4, 0);
        for (int z = 23; z <= 29; z++)
        for (int x = 78; x <= 82; x++)
        {
            m.Put(Cell(x, z) + 8, (x, z) switch { (80, 23) => 9u, (80, 29) => 10u, _ => 4u });
            m.Put(Cell(x, z) + 0x10, 3023, 2);
        }
        m.Put(Cell(78, 23) + 0x28, 19, 2);
        m.Put(0xaa18b0 + 19 * 20, Station);
        m.Put(Station + 2, 3, 1);
        return m;
    }

    [Fact]
    public void ScienceFootprintIncludingGatesResolvesToOneObjectSlot()
    {
        var m = Science();
        for (int z = 23; z <= 29; z++)
        for (int x = 78; x <= 82; x++)
            Assert.Equal(19, m.Slot(x, z));
        Assert.Equal(0, m.Slot(-1, 23));
        Assert.Equal(0, m.Slot(78, 128));
    }

    [Fact]
    public void FollowsLinksUntilAnObjectOfTypeThreeOrTheEnd()
    {
        var m = Science();
        m.Put(Cell(78, 23) + 0x28, 42, 2);
        m.Put(0xaa18b0 + 42 * 20, Other);
        m.Put(Other + 2, 2, 1);
        m.Put(Other + 10, 19, 2);
        Assert.Equal(19, m.Slot(80, 23));
        m.Put(Other + 10, 0, 2);
        Assert.Equal(0, m.Slot(80, 23));
        m.Put(Other + 10, 42, 2);
        Assert.Throws<InvalidDataException>(() => m.Slot(80, 23));
        m.Put(0xaa18b0 + 42 * 20, 0);
        Assert.Throws<InvalidDataException>(() => m.Slot(80, 23));
    }

    [Fact]
    public void SpecialRowExtendsByOneOnEitherSideBeforeNormalObjectResolution()
    {
        var m = Science();
        m.Put(0xa025d0, 79);
        m.Put(0xa025d4, 23);
        m.Put(0xa025d8, 81);
        m.Put(Map + 0x1eab66, 73, 2);
        foreach (int x in new[] { 77, 83 })
        {
            m.Put(Cell(x, 23) + 8, 5);
            m.Put(Cell(x, 23) + 0x24, 0);
        }
        Assert.Equal(new[] { 0, 73, 73, 73, 73, 73, 0 }, Enumerable.Range(77, 7).Select(x => m.Slot(x, 23)).ToArray());
        Assert.Equal(19, m.Slot(80, 24));
        m.Put(Cell(77, 23) + 0x24, 1);
        m.Put(Cell(77, 23) + 0x10, 3023, 2);
        Assert.Equal(19, m.Slot(77, 23));
    }
}
