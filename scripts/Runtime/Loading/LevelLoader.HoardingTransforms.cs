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
		float worldX = ( mapY - bbMinTy ) * TileGrid.TileWorldSize;
		float worldZ = -( mapX - bbMinTx ) * TileGrid.TileWorldSize;
		return new Vector3( worldX, 0f, worldZ );
	}

	private static Vector3 ConvertHoardingMapTileToWorldOrigin( int mapX, int mapY, int bbMinTx, int bbMinTy )
		=> ConvertMapTileToFloorWorldOrigin( mapX, mapY, bbMinTx, bbMinTy );
}
