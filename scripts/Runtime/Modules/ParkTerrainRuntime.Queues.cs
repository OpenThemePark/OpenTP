using Godot;
using System.Collections.Generic;

public enum QueueLayResult
{
	Blocked,
	Laid,
	Connected,
}

// A ride's queue is one chain of tiles from its entrance to a path. Game.exe picks each
// tile's queue.wad piece from its two neighbour bits (table 009D5C90, 0067EE90).
public sealed partial class ParkTerrainRuntime
{
	// Neighbour bits: row - 1, column + 1, row + 1, column - 1. A map coordinate is (row, column).
	private const int RowBefore = 0x01, ColumnAfter = 0x04, RowAfter = 0x10, ColumnBefore = 0x40;

	private static readonly Dictionary<int, (string Piece, int Degrees)> QueuePieces = new()
	{
		[0x11] = ("questra", 0), [0x44] = ("questra", 90),
		[0x10] = ("quedead", 0), [0x40] = ("quedead", 90), [0x01] = ("quedead", 180), [0x04] = ("quedead", 270),
		[0x14] = ("quebnd2", 0), [0x50] = ("quebnd2", 90), [0x41] = ("quebnd2", 180), [0x05] = ("quebnd2", 270),
	};

	private sealed class QueueChain
	{
		public Vector2I Ride;
		public Vector2I Entrance; // The ride tile the first queue tile opens on.
		public List<Vector2I> Cells = new();
		public Vector2I? Path;    // The path tile the last queue tile leads to.
		public Vector2I? Exit;    // The ride's exit path stub.
	}

	private readonly Dictionary<Vector2I, QueueChain> _queuesByRide = new();
	private readonly Dictionary<Vector2I, QueueChain> _queuesByCell = new();
	private readonly Dictionary<Vector2I, Node3D> _queueNodesByMapCoord = new();

	public static Vector2I NeighbourTile( Vector2I coord, TerrainPathConnectionFlags direction )
		=> GetNeighborCoord( coord.X, coord.Y, direction );

	public bool StartQueue( Vector2I ride, Vector2I cell, Vector2I entrance, Vector2I? exit )
	{
		if ( _tileGrid == null || !CanLayQueue( cell ) || !_tileGrid.PlacePath( cell.X, cell.Y ) )
			return false;

		var chain = new QueueChain { Ride = ride, Entrance = entrance, Exit = exit };
		chain.Cells.Add( cell );
		_queuesByRide[ride] = chain;
		_queuesByCell[cell] = chain;
		var ahead = cell + (cell - entrance);
		if ( IsNormalPath( ahead ) ) chain.Path = ahead;
		RefreshAround( new[] { cell } );
		return true;
	}

	/// <summary>
	/// Placed attractions with a queue: its tiles from the entrance outwards, the path it
	/// reaches, and the exit once a path tile is against it.
	/// </summary>
	internal IEnumerable<(Node3D Root, TpiObjectInfo Object, IReadOnlyList<Vector2I> Cells, Vector2I Entrance,
		Vector2I? Path, Vector2I? Exit)> QueueLayouts()
	{
		foreach ( var chain in _queuesByRide.Values )
			if ( _placedObjectsByAnchor.TryGetValue( chain.Ride, out var placed ) && GodotObject.IsInstanceValid( placed.Root ) &&
				 !placed.Root.IsQueuedForDeletion() )
				yield return (placed.Root, placed.Object, chain.Cells, chain.Entrance, chain.Path,
					chain.Exit is { } exit && IsNormalPath( exit ) && JoinsOtherPath( new[] { exit } ) ? exit : null);
	}

	/// <summary>The last tile of a ride's queue, or null when the ride has none.</summary>
	// Leave the old path intact until a replacement stroke is actually paid for.
	internal Vector2I? EditingQueue { get; set; }

	public Vector2I? QueueEnd( Vector2I ride )
		=> _queuesByRide.TryGetValue( ride, out var chain ) ? chain.Cells[^1] : null;

	public bool IsQueueConnected( Vector2I ride )
		=> _queuesByRide.TryGetValue( ride, out var chain ) && chain.Path.HasValue;

	/// <summary>Rides with a queue, and whether it reaches a path.</summary>
	public IEnumerable<(Node3D Root, bool Connected)> QueuedRides()
	{
		foreach ( var chain in _queuesByRide.Values )
			if ( _placedObjectsByAnchor.TryGetValue( chain.Ride, out var placed ) && GodotObject.IsInstanceValid( placed.Root ) )
				yield return (placed.Root, chain.Path.HasValue);
	}

	// 005e1ff5 -> 005e0940. Manual reopening checks the local exit,
	// unlike automatic opening by the queue tool (00660d80). Use the same
	// walkable path representation as QueueLayouts, without a route to the gate.
	internal bool CanReopenQueue( Node3D root )
	{
		foreach ( var chain in _queuesByRide.Values )
			if ( _placedObjectsByAnchor.TryGetValue( chain.Ride, out var placed ) && placed.Root == root )
				return chain.Path.HasValue && (chain.Exit is not { } exit ||
					IsNormalPath( exit ) && JoinsOtherPath( new[] { exit } ));
		return false;
	}

	public Vector2I? RideExit( Vector2I ride )
		=> _queuesByRide.TryGetValue( ride, out var chain ) ? chain.Exit : null;

	public Vector2I? UnfinishedQueueAt( Vector2I tile )
		=> _queuesByCell.TryGetValue( tile, out var chain ) && !chain.Path.HasValue && chain.Cells[^1] == tile ? chain.Ride : null;

	/// <summary>Rides whose queue reaches no path, with the last tile of that queue.</summary>
	public IEnumerable<(Vector2I Ride, Vector2I Tile)> UnfinishedQueues()
	{
		foreach ( var chain in _queuesByRide.Values )
			if ( !chain.Path.HasValue )
				yield return (chain.Ride, chain.Cells[^1]);
	}

	/// <summary>
	/// Rides whose exit leads nowhere, with the exit tile. One path tile against it is
	/// enough, whether or not that path goes on to the rest of the park.
	/// </summary>
	public IEnumerable<(Vector2I Ride, Vector2I Tile)> UnconnectedExits()
	{
		foreach ( var chain in _queuesByRide.Values )
			if ( chain.Exit is { } exit && !(IsNormalPath( exit ) && JoinsOtherPath( new[] { exit } )) )
				yield return (chain.Ride, exit);
	}

	/// <summary>What a stroke from the queue's end would do. The stroke starts on that end.</summary>
	public QueueLayResult PlanQueue( Vector2I ride, IReadOnlyList<Vector2I> stroke ) => PlanQueue( ride, stroke, out _, out _ );

	public int CountQueueCells( Vector2I ride, IReadOnlyList<Vector2I> stroke )
		=> PlanQueue( ride, stroke, out var cells, out _ ) == QueueLayResult.Blocked ? 0 : cells.Count;

	public QueueLayResult LayQueue( Vector2I ride, IReadOnlyList<Vector2I> stroke )
	{
		var result = PlanQueue( ride, stroke, out var cells, out var path );
		if ( result == QueueLayResult.Blocked )
			return result;

		var chain = _queuesByRide[ride];
		var changed = new List<Vector2I> { chain.Cells[^1] };
		if ( chain.Path is {} previous ) changed.Add( previous );
		foreach ( var cell in cells )
		{
			_tileGrid!.PlacePath( cell.X, cell.Y );
			chain.Cells.Add( cell );
			_queuesByCell[cell] = chain;
			changed.Add( cell );
		}
		chain.Path = path;
		if ( path.HasValue ) changed.Add( path.Value );
		RefreshAround( changed );
		return result;
	}

	private QueueLayResult PlanQueue( Vector2I ride, IReadOnlyList<Vector2I> stroke, out List<Vector2I> cells, out Vector2I? path )
	{
		cells = new List<Vector2I>();
		path = null;
		if ( _tileGrid == null || !_queuesByRide.TryGetValue( ride, out var chain ) || (chain.Path.HasValue && EditingQueue != ride) ||
			stroke.Count < 2 || stroke[0] != chain.Cells[^1] )
			return QueueLayResult.Blocked;

		for ( int i = 1; i < stroke.Count; i++ )
		{
			// Only a stroke that ends on a path joins it: running beside or into one does not.
			if ( IsNormalPath( stroke[i] ) )
			{
				if ( i != stroke.Count - 1 ) return QueueLayResult.Blocked;
				path = stroke[i];
				break;
			}
			if ( !CanLayQueue( stroke[i] ) ) return QueueLayResult.Blocked;
			cells.Add( stroke[i] );
		}

		return path.HasValue ? QueueLayResult.Connected : cells.Count > 0 ? QueueLayResult.Laid : QueueLayResult.Blocked;
	}

	/// <summary>Joins a restored save's queues to the path against their end.</summary>
	public bool TryConnectQueues( IReadOnlyCollection<Vector2I> newPaths, ICollection<Vector2I>? unjoined = null )
	{
		bool connected = false;
		foreach ( var chain in _queuesByRide.Values )
		{
			if ( chain.Path.HasValue || unjoined?.Contains( chain.Ride ) == true ) continue;
			var end = chain.Cells[^1];
			var previous = chain.Cells.Count > 1 ? chain.Cells[^2] : chain.Entrance;
			// Straight on first, then either side.
			var forward = end - previous;
			foreach ( var side in new[] { forward, new Vector2I( forward.Y, forward.X ), -new Vector2I( forward.Y, forward.X ) } )
			{
				var next = end + side;
				if ( !IsNormalPath( next ) || !Contains( newPaths, next ) ) continue;
				chain.Path = next;
				RefreshAround( new[] { end, next } );
				connected = true;
				break;
			}
		}
		return connected;

		static bool Contains( IReadOnlyCollection<Vector2I> set, Vector2I value )
		{
			foreach ( var item in set )
				if ( item == value ) return true;
			return false;
		}
	}

	/// <summary>Whether any of these path tiles touches a path outside the set.</summary>
	public bool JoinsOtherPath( IReadOnlyCollection<Vector2I> tiles )
	{
		var own = new HashSet<Vector2I>( tiles );
		foreach ( var tile in own )
			foreach ( var direction in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right } )
				if ( !own.Contains( tile + direction ) && IsNormalPath( tile + direction ) )
					return true;
		return false;
	}

	internal bool IsQueueCell( Vector2I tile ) => _queuesByCell.ContainsKey( tile );

	public bool IsNormalPath( Vector2I coord )
		=> _tileGrid != null && _tileGrid.InBounds( coord.X, coord.Y ) && !_queuesByCell.ContainsKey( coord ) &&
		   ( _tileGrid.IsPath( coord.X, coord.Y ) || _tileGrid.IsEntrance( coord.X, coord.Y ) );

	internal bool CanLayQueue( Vector2I coord )
		=> _tileGrid != null && _tileGrid.InBounds( coord.X, coord.Y ) && IsTileOwnedForConstruction( coord ) &&
		   !_queuesByCell.ContainsKey( coord ) && _tileGrid.GetRaw( coord.X, coord.Y ) == 0x00;

	// Demolishing a queue tile removes it and everything beyond it. The tile on the
	// entrance stays with the ride.
	private int TruncateQueue( Vector2I cell )
	{
		var chain = _queuesByCell[cell];
		int from = Mathf.Max( 1, chain.Cells.IndexOf( cell ) );
		return RemoveQueueCells( chain, from );
	}

	private void RemoveQueue( Vector2I ride )
	{
		if ( !_queuesByRide.TryGetValue( ride, out var chain ) )
			return;
		RemoveQueueCells( chain, 0 );
		_queuesByRide.Remove( ride );
	}

	private int RemoveQueueCells( QueueChain chain, int from )
	{
		int count = chain.Cells.Count - from;
		if ( count <= 0 || _tileGrid == null )
			return 0;

		var changed = new List<Vector2I>( chain.Cells.GetRange( from, count ) );
		foreach ( var cell in changed )
		{
			_tileGrid.RemovePath( cell.X, cell.Y );
			_queuesByCell.Remove( cell );
		}
		chain.Cells.RemoveRange( from, count );
		if ( chain.Path.HasValue ) changed.Add( chain.Path.Value );
		chain.Path = null;
		if ( from > 0 ) changed.Add( chain.Cells[^1] );
		RefreshAround( changed );
		return count;
	}

	private void ForgetQueuePath( Vector2I path )
	{
		foreach ( var chain in _queuesByRide.Values )
		{
			if ( chain.Path != path ) continue;
			chain.Path = null;
			RefreshAround( new[] { chain.Cells[^1] } );
		}
	}

	private void RefreshAround( IEnumerable<Vector2I> tiles )
	{
		var dirty = new HashSet<Vector2I>();
		foreach ( var tile in tiles )
			AddDirtyPathTileSet( dirty, tile );
		RefreshPathTiles( dirty );
	}

	private static int NeighbourBit( Vector2I from, Vector2I to )
	{
		var step = to - from;
		return step.X < 0 ? RowBefore : step.X > 0 ? RowAfter : step.Y > 0 ? ColumnAfter : ColumnBefore;
	}

	private (string Piece, int Degrees) ResolveQueuePiece( Vector2I coord )
	{
		var chain = _queuesByCell[coord];
		int index = chain.Cells.IndexOf( coord );
		bool last = index == chain.Cells.Count - 1;
		int back = NeighbourBit( coord, index == 0 ? chain.Entrance : chain.Cells[index - 1] );
		int mask = back;
		if ( !last ) mask |= NeighbourBit( coord, chain.Cells[index + 1] );
		else if ( chain.Path.HasValue ) mask |= NeighbourBit( coord, chain.Path.Value );

		if ( !QueuePieces.TryGetValue( mask, out var piece ) )
			piece = ("quedead", 0);

		// A straight piece's arch points away from the entrance.
		if ( piece.Piece == "questra" && (back == RowBefore || back == ColumnAfter) )
			piece.Degrees += 180;
		// The two bend models differ by which way the queue turns.
		int anticlockwise = ((back >> 2) | (back << 6)) & 0xff;
		if ( piece.Piece == "quebnd2" && mask == (back | anticlockwise) )
			piece.Piece = "quebnd1";

		// The piece that opens onto a path.
		if ( last && chain.Path.HasValue )
			piece.Piece = piece.Piece switch
			{
				"questra" => "queend",
				"quebnd2" => "quebin1",
				"quebnd1" => "quebin2",
				_ => piece.Piece,
			};
		return piece;
	}

	private void RefreshQueueTile( Vector2I coord )
	{
		if ( _queueNodesByMapCoord.Remove( coord, out var old ) && GodotObject.IsInstanceValid( old ) )
		{
			old.GetParent()?.RemoveChild( old ); // Frees the name for the replacement.
			old.QueueFree();
		}
		if ( !_queuesByCell.ContainsKey( coord ) || _pathTilesNode == null || _sceneRoot is not LevelLoader loader ||
			!TryGetTerrainTileWorldCenter( coord.X, coord.Y, out var centre ) )
			return;

		var (piece, degrees) = ResolveQueuePiece( coord );
		var node = loader.SpawnQueuePiece( piece, degrees, centre, _pathTilesNode );
		if ( node == null )
			return;
		node.Name = $"queue_{coord.X}_{coord.Y}_{piece}_{degrees}";
		node.SetMeta( "dbg_path_map_x", coord.X );
		node.SetMeta( "dbg_path_map_y", coord.Y );
		_queueNodesByMapCoord[coord] = node;
	}
}
