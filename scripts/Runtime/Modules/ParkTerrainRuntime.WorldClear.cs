using Godot;
using OpenTP.Simulation.World;
using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class ParkTerrainRuntime
{
	// Only plain rectangular features with no use, queue, hidden footprint or scripted watering.
	// Keep the uncertain cases intact. Rides have their own age and usage state.
	private static bool IsWorldDecoration( TpiObjectInfo info )
		=> info.Category.Equals( "features", StringComparison.OrdinalIgnoreCase ) &&
			!info.IsChoosable && !info.HasQueue && !info.IsObstacle && !info.IsSpecial && !info.IsPhotoBooth &&
			!info.Usage.RequiresWatering && info.Upgrades.Length > 0 && info.Upgrades[0].InitCapacity == 0 &&
			info.Upgrades[0].CostOfUpgrade > 0 && info.Upgrades[0].ScrapValueByYear.Length >= 4 &&
			IsSolidFootprint( info.Shape );

	// The raw SAM block starts with a delimiter. Inspect the same cells that placement stamped.
	private static bool IsSolidFootprint( string shape )
	{
		var cells = PlacementValidator.ParseShape( shape );
		if ( cells.Count == 0 || cells.Any( cell => cell.Type != '*' ) ) return false;
		int width = cells.Max( cell => cell.Dx ) - cells.Min( cell => cell.Dx ) + 1;
		int height = cells.Max( cell => cell.Dy ) - cells.Min( cell => cell.Dy ) + 1;
		return cells.Count == (long)width * height;
	}

	internal static void RestoreWorldDecorationDate( Node3D root, TpiObjectInfo info, long? built, long now )
	{
		if ( !IsWorldDecoration( info ) ) return;
		// Registration stamps 'now'. A legacy save without the date must not get a fresh full refund.
		if ( built is { } time && time >= 0 && time <= now ) root.SetMeta( BuiltAtMeta, time );
		else root.RemoveMeta( BuiltAtMeta );
	}

	/// <summary>World tool 0x3a, tp.exe 00525da3..00525e25. No land-purchase snapping.</summary>
	internal (int Objects, int Paths) ClearWorldLand( Vector2I a, Vector2I b )
	{
		if ( _tileGrid is not { } grid || _sceneRoot is not LevelLoader { IsWorldPark: true } level ||
			level.Finance is not { } finance ) return default;
		WorldLand.Point Point( Vector2I p ) => new( p.Y - _bbMinTy, p.X - _bbMinTx );
		Vector2I Coord( int x, int y ) => new( y + _bbMinTx, x + _bbMinTy );
		var area = new WorldLand.Selection( Point( a ), Point( b ) );
		if ( area.Left < 0 || area.Top < 0 || area.Right >= 128 || area.Bottom >= 128 ||
			!grid.InBounds( a.X, a.Y ) || !grid.InBounds( b.X, b.Y ) ) return default;

		var dirty = new HashSet<Vector2I>();
		int objects = 0, paths = 0;
		// Preserve active building and queue links even when restored without a visual state.
		var attached = new HashSet<Vector2I>();
		foreach ( var chain in _queuesByRide.Values )
		{
			if ( chain.Path is { } path ) attached.Add( path );
			if ( chain.Exit is { } exit ) attached.Add( exit );
		}
		foreach ( var placed in _placedObjectsByAnchor.Values )
			foreach ( var link in placed.BuildingLinks ) attached.Add( link.Coord );

		// 005367b6 -> 00522790. Bit 0x20 alone does not protect an isolated path.
		// A stored visual may outlive its owner. Without the full native mask, retain
		// it if any of the eight neighbours could still provide a connection.
		bool CanClearVisual( Vector2I c )
		{
			if ( !_pathTileStatesByMapCoord.TryGetValue( c, out var visual ) ) return true;
			if ( visual.Kind != TerrainPathTileKind.Normal ) return false;
			byte possibleLinks = 0;
			for ( int i = 0; i < 8; ++i )
			{
				int row = i is 0 or 1 or 7 ? -1 : i is 3 or 4 or 5 ? 1 : 0;
				int column = i is 1 or 2 or 3 ? 1 : i is 5 or 6 or 7 ? -1 : 0;
				var n = c + new Vector2I( row, column );
				if ( grid.IsPath( n.X, n.Y ) || grid.IsEntrance( n.X, n.Y ) ||
					_placedObjectAnchorByMapCoord.ContainsKey( n ) || _obstaclePaths.Contains( n ) )
					possibleLinks |= (byte)(1 << i);
			}
			return WorldLandEffects.CanRemovePath( 0x20, possibleLinks );
		}

		WorldLandClearing.Cell Read( int x, int y )
		{
			var c = Coord( x, y );
			if ( !grid.InBounds( c.X, c.Y ) ) return default;
			if ( _placedObjectAnchorByMapCoord.TryGetValue( c, out var anchor ) )
			{
				var id = Point( anchor );
				return new( 4, (ushort)(id.Y * 128 + id.X + 1) );
			}
			return grid.IsPath( c.X, c.Y ) && !_queuesByCell.ContainsKey( c ) && !_obstaclePaths.Contains( c ) &&
				!attached.Contains( c ) && CanClearVisual( c ) && IsTileOwnedForConstruction( c ) ? new( 1 ) : default;
		}

		void Demolish( int x, int y )
		{
			// 00527d60 -> 004d99e0. A missing live object is a no-op, even with a footprint.
			if ( !_placedObjectAnchorByMapCoord.TryGetValue( Coord( x, y ), out var anchor ) ||
				!_placedObjectsByAnchor.TryGetValue( anchor, out var item ) || !IsWorldDecoration( item.Object ) ||
				item.BuildingLinks.Length != 0 || item.PhotoParent != null || _queuesByRide.ContainsKey( anchor ) ||
				!GodotObject.IsInstanceValid( item.Root ) || item.Root.IsQueuedForDeletion() ||
				!item.Root.HasMeta( BuiltAtMeta ) ) return;
			foreach ( var tile in item.Footprint )
			{
				var p = Point( tile );
				if ( p.X < area.Left || p.X > area.Right || p.Y < area.Top || p.Y > area.Bottom ||
					!IsTileOwnedForConstruction( tile ) || grid.GetRaw( tile.X, tile.Y ) != ObjectFootprintTileValue ||
					!_placedObjectAnchorByMapCoord.TryGetValue( tile, out var owner ) || owner != anchor ) return;
			}

			long age = level.ParkTimeTicks - item.Root.GetMeta( BuiltAtMeta ).AsInt64();
			var first = item.Object.Upgrades[0];
			if ( age < 0 || !TryRemovePlacedObject( anchor, dirty, out _, out _ ) ) return;
			finance.AddIncome( WorldLandEffects.Refund( first.CostOfUpgrade, age, 0,
				first.ScrapValueByYear, first.ScrapValueByYear[0] ) );
			objects++;
		}

		void RemovePath( int x, int y )
		{
			var c = Coord( x, y );
			// 005367a0(0,0) on plain path type 1 does not call 004d0190.
			if ( !grid.RemovePath( c.X, c.Y ) ) return;
			_pathTileStatesByMapCoord.Remove( c );
			AddDirtyPathTileSet( dirty, c );
			paths++;
		}

		WorldLandClearing.Dispatch( area, Read, Demolish, RemovePath );
		RefreshPathTiles( dirty );
		return (objects, paths);
	}
}
