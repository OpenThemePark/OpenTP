using Godot;

public partial class LevelLoader
{
	private static Vector2 ConvertHoardingMapPointToDisplaySpace( float mapX, float mapY, int bbMinTx, int bbMinTy )
		=> new( mapY - bbMinTy, mapX - bbMinTx );

	private static Vector2I ConvertHoardingMapTileToParkTile( int mapX, int mapY, int bbMinTx, int bbMinTy )
	{
		var display = ConvertHoardingMapPointToDisplaySpace( mapX, mapY, bbMinTx, bbMinTy );
		return new Vector2I(
			bbMinTx + Mathf.RoundToInt( display.Y ),
			bbMinTy + Mathf.RoundToInt( display.X ) );
	}

	private static Vector3 ConvertMapTileToFloorWorldOrigin( int mapX, int mapY, int bbMinTx, int bbMinTy )
	{
		var position = OpenTP.Simulation.World.ParkMapTransform.TileOrigin(
			mapX, mapY, bbMinTx, bbMinTy, TileGrid.TileWorldSize );
		return new Vector3( position.X, 0f, position.Z );
	}

	private static Vector3 ConvertHoardingMapTileToWorldOrigin( int mapX, int mapY, int bbMinTx, int bbMinTy )
		=> ConvertMapTileToFloorWorldOrigin( mapX, mapY, bbMinTx, bbMinTy );
}
