using Godot;

/// <summary>
/// Where the first person walker may set foot. base.map marks walls (and water park's
/// river) 0x01, lakes 0x10, and science and jungle's rivers 0x03; an opened bridge
/// obstacle lays a deck over them, the ',' cells of its Obstacle.AfterShape.
/// </summary>
public partial class LevelLoader
{
	public Vector2I MapTileAt( Vector3 world )
	{
		var local = ToLocal( world );
		var (x, y) = OpenTP.Simulation.World.ParkMapTransform.WorldToRelativeTile( local.X, local.Z, TileGrid.TileWorldSize );
		return new Vector2I( _bbMinTx + Mathf.FloorToInt( x ), _bbMinTy + Mathf.FloorToInt( y ) );
	}

	public Vector3 MapTileCentre( Vector2I tile )
	{
		var centre = OpenTP.Simulation.World.ParkMapTransform.TileCenter(
			tile.X, tile.Y, _bbMinTx, _bbMinTy, TileGrid.TileWorldSize );
		var world = ToGlobal( new Vector3( centre.X, 0f, centre.Z ) );
		if ( TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float height ) )
			world.Y = height;
		return world;
	}

	/// <summary>True on the deck of a bridge that has been opened.</summary>
	public bool IsOpenDeck( Vector2I tile )
	{
		if ( GetNodeOrNull( "obstacles" ) is not { } obstacles )
			return false;

		foreach ( var obstacle in obstacles.GetChildren() )
			if ( obstacle.HasMeta( "obstacle_open" ) && obstacle.HasMeta( "bridge_deck" ) &&
				 obstacle.GetMeta( "bridge_deck" ).AsGodotArray<Vector2I>().Contains( tile ) )
				return true;

		return false;
	}

	internal string FootstepAt( Vector3 world )
	{
		var tile = MapTileAt( world );
		if ( _terrainModule.IsWaterOrWall( tile ) && !IsOpenDeck( tile ) )
			return "";
		return CamcorderFootsteps.Surface( CurrentLevel, _terrainModule.IsQueueCell( tile ), _terrainModule.IsNormalPath( tile ) );
	}

	public bool CanWalkAt( Vector3 world )
	{
		var tile = MapTileAt( world );
		return IsOpenDeck( tile ) || !_terrainModule.IsWaterOrWall( tile );
	}
}
