using Godot;

public partial class LevelLoader
{
	public bool TryProjectMouseToTerrainTileWorld( Camera3D camera, Vector2 mousePos, out Vector2I mapCoord, out Vector3 worldCenter )
	{
		worldCenter = default;
		if ( !TryMouseToTerrainTileLocal( camera, mousePos, out mapCoord, out var localCenter ) )
			return false;

		if ( _floorTilesByMapCoord.TryGetValue( mapCoord, out var floorTile ) &&
			 GodotObject.IsInstanceValid( floorTile ) &&
			 TryGetFloorTileVisualY( floorTile, out float visualY ) )
			localCenter.Y = visualY;

		worldCenter = GlobalTransform * localCenter;
		return true;
	}

	public bool TryGetTerrainTileWorldCenter( int tx, int ty, out Vector3 worldCenter )
	{
		worldCenter = default;
		if ( !_floorTilesByMapCoord.TryGetValue( new Vector2I( tx, ty ), out var floorTile ) ||
			 !GodotObject.IsInstanceValid( floorTile ) )
			return false;

		const float tileSize = TileGrid.TileWorldSize;
		int relativeTx = tx - _bbMinTx;
		int relativeTy = ty - _bbMinTy;
		var localCenter = new Vector3(
			( relativeTy + 0.5f ) * tileSize,
			0f,
			-( relativeTx + 0.5f ) * tileSize );
		if ( TryGetFloorTileVisualY( floorTile, out float visualY ) )
			localCenter.Y = visualY;

		worldCenter = GlobalTransform * localCenter;
		return true;
	}

	public bool IsTerrainTileBuildable( int tx, int ty )
		=> _tileGrid != null && _tileGrid.IsBuildable( tx, ty );

	public bool IsTerrainTilePath( int tx, int ty )
		=> _tileGrid != null && _tileGrid.IsPath( tx, ty );

	private bool TryMouseToTerrainTileLocal( Camera3D camera, Vector2 mousePos, out Vector2I mapCoord, out Vector3 localCenter )
	{
		mapCoord = default;
		localCenter = default;
		if ( camera == null || _floorTilesByMapCoord.Count == 0 )
			return false;

		var rayOrigin = camera.ProjectRayOrigin( mousePos );
		var rayDirection = camera.ProjectRayNormal( mousePos ).Normalized();
		var inverse = GlobalTransform.AffineInverse();
		var localOrigin = inverse * rayOrigin;
		var localTarget = inverse * ( rayOrigin + rayDirection * 1000f );
		var localDirection = ( localTarget - localOrigin ).Normalized();

		if ( Mathf.Abs( localDirection.Y ) < 0.0001f )
			return false;

		float t = -localOrigin.Y / localDirection.Y;
		if ( t < 0f )
			return false;

		var hit = localOrigin + localDirection * t;
		const float tileSize = TileGrid.TileWorldSize;
		int relativeTy = Mathf.FloorToInt( hit.X / tileSize );
		int relativeTx = Mathf.FloorToInt( -hit.Z / tileSize );
		int tx = _bbMinTx + relativeTx;
		int ty = _bbMinTy + relativeTy;

		if ( (uint)tx >= TileGrid.Width || (uint)ty >= TileGrid.Height )
			return false;

		mapCoord = new Vector2I( tx, ty );
		localCenter = new Vector3(
			( relativeTy + 0.5f ) * tileSize,
			0f,
			-( relativeTx + 0.5f ) * tileSize );
		return true;
	}

	private static bool TryGetFloorTileVisualY( MeshInstance3D floorTile, out float visualY )
	{
		visualY = 0f;
		if ( !floorTile.HasMeta( "dbg_floor_center_y" ) )
			return false;

		var value = floorTile.GetMeta( "dbg_floor_center_y" );
		if ( value.VariantType != Variant.Type.Float )
			return false;

		visualY = (float)value;
		return true;
	}
}
