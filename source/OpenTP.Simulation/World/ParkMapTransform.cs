namespace OpenTP.Simulation.World;

/// <summary>Canonical conversion between raw SAM/base.map tile coordinates and park-local world XZ.</summary>
public readonly record struct ParkTileWorldPosition(float X, float Z);

public static class ParkMapTransform
{
    public static ParkTileWorldPosition TileOrigin(
        int mapX,
        int mapY,
        int minMapX,
        int minMapY,
        float tileSize)
        => new((mapY - minMapY) * tileSize, -(mapX - minMapX) * tileSize);

    public static ParkTileWorldPosition EngineOffsetOrigin(
        int engineX,
        int engineY,
        float tileSize)
        => new(engineX * tileSize, -engineY * tileSize);

    public static ParkTileWorldPosition TileCenter(
        int mapX,
        int mapY,
        int minMapX,
        int minMapY,
        float tileSize)
        => new(((mapY - minMapY) + 0.5f) * tileSize, -((mapX - minMapX) + 0.5f) * tileSize);

    /// <summary>Returns fractional offsets from the minimum map X and Y coordinates.</summary>
    public static (float MapX, float MapY) WorldToRelativeTile(float worldX, float worldZ, float tileSize)
        => (-worldZ / tileSize, worldX / tileSize);

    /// <summary>
    /// Determines whether base terrain should be drawn. SAM obstacle ownership is deliberately
    /// absent: an obstacle footprint describes placement/buildability, not a physical terrain hole.
    /// </summary>
    public static bool IsBoundaryRunAdjacentToEntrance(
        int mapX,
        int mapY,
        System.Func<int, int, byte> getBaseAttribute)
    {
        if (getBaseAttribute(mapX, mapY) != 0x01)
            return false;

        foreach (int direction in new[] { -1, 1 })
        {
            int candidateY = mapY + direction;
            while (true)
            {
                byte attribute = getBaseAttribute(mapX, candidateY);
                if (attribute == 0x01)
                {
                    candidateY += direction;
                    continue;
                }

                if (attribute == 0x08)
                    return true;

                break;
            }
        }

        return false;
    }

    public static bool ShouldRenderFloorTile(
        byte baseAttribute,
        bool exteriorEmpty,
        bool outerBoundary,
        bool boundaryWaterOpening,
        bool entranceBoundary,
        bool hasMaterial)
        => hasMaterial &&
            ((baseAttribute == 0x00 && !exteriorEmpty) ||
             (baseAttribute == 0x01 && ((outerBoundary && !boundaryWaterOpening) || entranceBoundary)) ||
             baseAttribute == 0x08);
}
