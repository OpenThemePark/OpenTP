using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkMapTransformTests
{
    [Fact]
    public void TileOriginUsesMapAxesAndTerrainRectOrigin()
    {
        var world = ParkMapTransform.TileOrigin(mapX: 47, mapY: 17, minMapX: 4, minMapY: 0, tileSize: 10f);

        Assert.Equal(170f, world.X);
        Assert.Equal(-430f, world.Z);
    }

    [Fact]
    public void TileCenterIsHalfTileFromItsMappedOrigin()
    {
        var world = ParkMapTransform.TileCenter(mapX: 47, mapY: 17, minMapX: 4, minMapY: 0, tileSize: 10f);

        Assert.Equal(175f, world.X);
        Assert.Equal(-435f, world.Z);
    }

    [Fact]
    public void WorldToRelativeTileIsTheInverseOfTheParkMapAxes()
    {
        var world = ParkMapTransform.TileCenter(mapX: 47, mapY: 17, minMapX: 4, minMapY: 0, tileSize: 10f);

        var relative = ParkMapTransform.WorldToRelativeTile(world.X, world.Z, tileSize: 10f);

        Assert.Equal(43.5f, relative.MapX);
        Assert.Equal(17.5f, relative.MapY);
    }

    [Fact]
    public void EngineOffsetsMapDirectlyFromEngineAxesToWorldXZ()
    {
        var world = ParkMapTransform.EngineOffsetOrigin(
            engineX: 46, engineY: 17, tileSize: 10f);

        Assert.Equal(460f, world.X);
        Assert.Equal(-170f, world.Z);
    }

    [Fact]
    public void BoundaryTilesInTheContiguousRunBesideAnEntranceAreFloorOwned()
    {
        var attributes = new Dictionary<(int X, int Y), byte>
        {
            [(21, 44)] = 0x01, [(21, 45)] = 0x01, [(21, 46)] = 0x01,
            [(21, 47)] = 0x08, [(21, 48)] = 0x08,
            [(21, 49)] = 0x01, [(21, 50)] = 0x01, [(21, 51)] = 0x01,
            [(30, 30)] = 0x01,
        };
        byte GetAttribute(int x, int y) => attributes.GetValueOrDefault((x, y));

        Assert.True(ParkMapTransform.IsBoundaryRunAdjacentToEntrance(21, 44, GetAttribute));
        Assert.True(ParkMapTransform.IsBoundaryRunAdjacentToEntrance(21, 46, GetAttribute));
        Assert.True(ParkMapTransform.IsBoundaryRunAdjacentToEntrance(21, 49, GetAttribute));
        Assert.True(ParkMapTransform.IsBoundaryRunAdjacentToEntrance(21, 51, GetAttribute));
        Assert.False(ParkMapTransform.IsBoundaryRunAdjacentToEntrance(30, 30, GetAttribute));
    }

    [Theory]
    [InlineData(0x00, false, false, false, false, true, true)]
    [InlineData(0x08, false, false, false, false, true, true)]
    [InlineData(0x01, false, false, false, false, true, false)]
    [InlineData(0x01, false, false, false, true, true, true)]
    [InlineData(0x01, false, true, false, false, true, true)]
    [InlineData(0x01, false, true, true, false, true, false)]
    [InlineData(0x00, true, false, false, false, true, false)]
    [InlineData(0x03, false, false, false, false, true, false)]
    [InlineData(0x00, false, false, false, false, false, false)]
    public void FloorRenderingDependsOnTerrainClassNotObstacleOwnership(
        int baseAttribute,
        bool exteriorEmpty,
        bool outerBoundary,
        bool boundaryWaterOpening,
        bool entranceBoundary,
        bool hasMaterial,
        bool expected)
    {
        Assert.Equal(
            expected,
            ParkMapTransform.ShouldRenderFloorTile(
                (byte)baseAttribute,
                exteriorEmpty,
                outerBoundary,
                boundaryWaterOpening,
                entranceBoundary,
                hasMaterial));
    }
}
