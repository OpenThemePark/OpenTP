using Godot;

public partial class LevelLoader
{
	private static Vector3 ConvertMapTileToFloorWorldOrigin( int mapX, int mapY, int bbMinTx, int bbMinTy )
	{
		var position = OpenTP.Simulation.World.ParkMapTransform.TileOrigin(
			mapX, mapY, bbMinTx, bbMinTy, TileGrid.TileWorldSize );
		return new Vector3( position.X, 0f, position.Z );
	}
}
