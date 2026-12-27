using Godot;
using System.Collections.Generic;
using System.Linq;
using OpenTP;

// What a save takes from the map, and what restoring one needs.
public partial class ParkTerrainRuntime
{
	/// <summary>Tiles a save had built on belong to the park, whatever land was since bought.</summary>
	public void UnlockRestoredTiles( IEnumerable<Vector2I> tiles, bool building = false )
	{
		foreach ( var tile in tiles.ToList() )
		{
			if ( _tileGrid?.Claim( tile.X, tile.Y, building ) == true )
				_restoredTiles.Add( tile );
			if ( _lockedHoardingTiles.Remove( tile ) )
				ApplyHoardingTileVisual( tile );
		}
	}

	// A wall or the lake's outline no longer holds what the save had built over it.
	private readonly HashSet<Vector2I> _restoredTiles = new();

	// The level draws no floor under its walls; a restored tile there takes its neighbour's height.
	private bool TryGetRestoredFloor( Vector2I tile, out TerrainFloorTileInfo floor )
	{
		floor = default!;
		if ( !_restoredTiles.Contains( tile ) && !_clearedWalls.Contains( tile ) )
			return false;
		for ( int reach = 1; reach <= 4; reach++ )
			foreach ( var step in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down } )
				if ( _floorTilesByMapCoord.TryGetValue( tile + step * reach, out floor! ) )
					return true;
		return false;
	}

	/// <summary>Adds the placed objects, their queues and the paths.</summary>
	public void CaptureSave( ParkSnapshot save )
	{
		if ( _tileGrid == null )
			return;

		foreach ( var placed in _placedObjectsByAnchor.Values )
		{
			if ( !GodotObject.IsInstanceValid( placed.Root ) || placed.Root.IsQueuedForDeletion() || placed.Footprint.Count == 0 )
				continue;
			var cells = PlacementValidator.GetPlacedShapeCells( placed.Object, placed.Anchor.X, placed.Anchor.Y );
			var origin = PlacementValidator.ShapeOrigin( placed.Object );
			var saved = new SavedObject
			{
				TypeId = placed.Object.Id,
				WorldBuiltAtTicks = _sceneRoot is LevelLoader { IsWorldPark: true } &&
					IsWorldDecoration( placed.Object ) && placed.Root.HasMeta( BuiltAtMeta )
					? placed.Root.GetMeta( BuiltAtMeta ).AsInt64() : null,
				Angle = LevelLoader.AngleOfTurns( placed.Object.PlacementTurns ),
				TopLeft = new SavedTile( placed.Anchor.X + origin.X, placed.Anchor.Y + origin.Y ),
				PhotoParent = placed.PhotoParent is { } parent ? new SavedTile( parent.X, parent.Y ) : null,
			};
			foreach ( var cell in cells )
				if ( cell.IsEntrance )
				{
					saved.Entrance = new SavedTile( cell.TileX, cell.TileY );
					break;
				}
			if ( _queuesByRide.TryGetValue( placed.Anchor, out var chain ) )
			{
				saved.Entrance = new SavedTile( chain.Entrance.X, chain.Entrance.Y );
				saved.Queue = chain.Cells.Select( c => new SavedTile( c.X, c.Y ) ).ToList();
				// The footprint tile against the path stub of the exit.
				if ( chain.Exit is { } exit )
					foreach ( var cell in placed.Footprint )
						if ( (cell - exit).LengthSquared() == 1 )
						{
							saved.Exit = new SavedTile( cell.X, cell.Y );
							break;
						}
			}
			saved.Track = LevelLoader.TrackOf( placed.Root );
			if ( LevelLoader.CapturedCircuit( placed.Root ) is { } circuit )
				saved.Circuit = circuit.Sections.Select( s => new SavedTile( s.Tile.X, s.Tile.Y ) ).ToList();
			if ( placed.Root.GetNodeOrNull<CircuitLayout>( "Circuit" ) is { Addons.Count: > 0 } route )
				saved.TrackAddons = [.. route.Addons];
			save.Objects.Add( saved );
		}

		for ( int y = 0; y < 128; y++ )
			for ( int x = 0; x < 128; x++ )
				if ( _tileGrid.InBounds( x, y ) && _tileGrid.IsPath( x, y ) && !_queuesByCell.ContainsKey( new Vector2I( x, y ) ) )
					save.Paths.Add( new SavedTile( x, y ) );
	}
}
