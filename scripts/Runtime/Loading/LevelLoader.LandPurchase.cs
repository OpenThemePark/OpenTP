using Godot;
using OpenTP;
using System;
using System.Collections.Generic;
using System.Linq;

using WorldLand = OpenTP.Simulation.World.WorldLand;

/// <summary>Theme Park World land tool 0x39, tp.exe 00525c4e..00525da2.</summary>
public partial class LevelLoader
{
	private readonly List<SavedLandPurchase> _landPurchases = new();
	private readonly Dictionary<Vector2I, int> _landRail = new();
	private readonly HashSet<Vector2I> _landRailFootprint = new();
	private readonly HashSet<Vector2I> _baseLandLocks = new();

	// Cells of the fence's frame: X counts columns, Y rows, from its anchor.
	private readonly HashSet<Vector2I> _ownedCells = new();
	private readonly HashSet<Vector2I> _landLocks = new();
	private readonly HashSet<Vector2I> _landNotForSale = new();
	private TpiLevelInfo? _landLevel;
	private OpenTP.Simulation.World.WorldLandSurface? _worldLandSurface;
	private Vector2I _landOrigin, _landEnd;

	/// <summary>Records what the park owns at load: the blocks inside its fence.</summary>
	private void InitializeLand( TpiLevelInfo level, IEnumerable<Vector2I> outside, IEnumerable<Vector2I> forecourt,
		int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy, IEnumerable<Vector2I> permanentLocks )
	{
		_landLevel = level;
		_baseLandLocks.UnionWith( permanentLocks );
		_landOrigin = new Vector2I( bbMinTx, bbMinTy );
		_landEnd = new Vector2I( bbMaxTx, bbMaxTy );
		_landLocks.UnionWith( outside );
		_landNotForSale.UnionWith( forecourt );
		var all = EnumerateFloorCandidateCoords( bbMinTx, bbMaxTx, bbMinTy, bbMaxTy ).ToArray();
		foreach ( var cell in HoardedTiles( level, all, bbMinTx, bbMinTy ) )
			_ownedCells.Add( CellOf( cell ) );
		IndexLandRail( HoardingLine(level) );
	}

	private void ResetLand()
	{
		_sceneryTops = null;
		_landLevel = null;
		_worldLandSurface = null;
		_landPurchases.Clear();
		_landRail.Clear();
		_landRailFootprint.Clear();
		_baseLandLocks.Clear();
		_ownedCells.Clear();
		_landLocks.Clear();
		_landNotForSale.Clear();
		_fencePieces.Clear();
	}

	private Vector2I CellOf( Vector2I tile )
	{
		var from = tile - _landOrigin - HoardingAnchor( _landLevel! ) - Vector2I.One;
		return new Vector2I( from.Y, from.X );
	}

	// The click frame uses column,row. Godot floor coordinates use row,column.
	private WorldLand.Point RelativeLandPoint( Vector2I tile ) => new( tile.Y-_landOrigin.Y, tile.X-_landOrigin.X );

	private void IndexLandRail( List<Vector2I> line )
	{
		_landRail.Clear();
		_landRailFootprint.Clear();
		var anchor = _landOrigin + HoardingAnchor( _landLevel! );
		for ( int i=0; i<line.Count; i++ )
		{
			var at = anchor + new Vector2I( line[i].Y, line[i].X );
			int mask = i==0 ? 0 : FenceBit( line[i-1]-line[i] );
			if ( i+1<line.Count ) mask |= FenceBit( line[i+1]-line[i] );
			_landRail[at] = mask;
			for ( int dx=0; dx<2; ++dx )
			for ( int dy=0; dy<2; ++dy )
				_landRailFootprint.Add( at + new Vector2I(dx,dy) );
		}
	}

	private WorldLand.Point SnapLand( Vector2I tile )
	{
		if ( _landLevel==null ) return RelativeLandPoint(tile);
		var anchor = HoardingAnchor( _landLevel );
		return WorldLand.Snap( RelativeLandPoint(tile), new(anchor.Y,anchor.X),
			_landEnd.Y-_landOrigin.Y+1, _landEnd.X-_landOrigin.X+1 );
	}

	public Godot.Collections.Array<Vector2I> LandRectangle( Vector2I a, Vector2I b )
	{
		var selection = new WorldLand.Selection( SnapLand(a), SnapLand(b) );
		var tiles = new Godot.Collections.Array<Vector2I>();
		for ( int y=selection.Top; y<=selection.Bottom+1; ++y )
		for ( int x=selection.Left; x<=selection.Right+1; ++x )
			tiles.Add( _landOrigin + new Vector2I(y,x) );
		return tiles;
	}

	public int LandCellPrice => Finance?.Tuning.Costs.MapCell ?? 0;

	private WorldLand.Cell ReadLand( int x, int y )
	{
		var tile = _landOrigin + new Vector2I(y,x);
		// 005311c0 leaves the two rows under a fence locked. The two consecutive
		// 7/30 tests read the ground layer separately (00531c4b, 00531d3c, 00531e90, 00531f6a).
		bool locked = _landRailFootprint.Contains(tile) || !_ownedCells.Contains(CellOf(tile));
		return new( locked, _landRail.GetValueOrDefault(tile), _worldLandSurface?.GroundType(x,y) ?? 0 );
	}

	private WorldLand.Quote QuoteLand( WorldLand.Selection selection, int? restoredBudget = null )
	{
		if ( _landLevel==null ) return default;
		var gate = HoardingLine( _landLevel );
		var anchor = HoardingAnchor( _landLevel );
		WorldLand.Point Post( Vector2I p ) => new( anchor.Y+p.X, anchor.X+p.Y );
		return WorldLand.Evaluate( selection, Post(gate[0]), Post(gate[^1]), ReadLand,
			restoredBudget ?? Finance?.Balance ?? int.MaxValue, LandCellPrice );
	}

	public bool CanBuyLand( Vector2I a, Vector2I b ) =>
		QuoteLand( new(SnapLand(a), SnapLand(b)) ).Accepted;

	public bool BuyLand( Vector2I a, Vector2I b )
	{
		var selection = new WorldLand.Selection( SnapLand(a), SnapLand(b) );
		var quote = QuoteLand( selection );
		if ( !quote.Accepted ) return false;
		int before = _ownedCells.Count;
		var rail = ExtendLand( selection );
		if ( _ownedCells.Count != before )
			_landPurchases.Add( new( selection.First.X, selection.First.Y, selection.Last.X, selection.Last.Y ) );
		ApplyLandPerimeter( rail );
		// 00525d5a reads the total then 004d01f0 subtracts it from cash.
		if ( quote.Cells>0 ) Finance?.PayTiles( quote.Cells, LandCellPrice );
		return true;
	}

	private List<Vector2I> ExtendLand( WorldLand.Selection selection )
	{
		// 005327e0 walks the four sides and closes the rail. The existing
		// edge tracer represents cells by the coordinates between rail centres.
		for ( int y=selection.Top+1; y<=selection.Bottom; y++ )
		for ( int x=selection.Left+1; x<=selection.Right; x++ )
		{
			var tile = _landOrigin + new Vector2I(y,x);
			_ownedCells.Add( CellOf(tile) );
			_landLocks.Remove(tile);
		}
		var rail = TraceFence();
		IndexLandRail( rail );
		return rail;
	}

	private void ApplyLandPerimeter( List<Vector2I> rail )
	{
		var locks = new HashSet<Vector2I>( _landLocks );
		locks.UnionWith( _baseLandLocks );
		locks.UnionWith( _landRailFootprint );
		_terrainModule.SetLockedHoardingTiles( locks );
		ApplyParkLockBrightnessMask( locks, Array.Empty<Vector2I>(), Array.Empty<Vector2I>() );
		ApplyTerrainBrightnessMask( preservePose: true );
		SpawnFence( rail );
		UpdateTourGround();
	}

	private bool RestoreLandPurchases( List<SavedLandPurchase>? purchases )
	{
		if ( purchases == null || purchases.Count == 0 ) return true;
		if ( !IsWorldPark || _landLevel == null || purchases.Count > 64 * 64 ) return false;

		// Changes remain in the private geometry until the whole sequence passes.
		// Do not replay clicks, sound, construction payments or accounting.
		var originalCells = _ownedCells.ToArray();
		var originalLocks = _landLocks.ToArray();
		List<Vector2I> rail = HoardingLine( _landLevel );
		bool Reject()
		{
			_ownedCells.Clear();
			_ownedCells.UnionWith( originalCells );
			_landLocks.Clear();
			_landLocks.UnionWith( originalLocks );
			IndexLandRail( HoardingLine(_landLevel!) );
			return false;
		}
		foreach ( var purchase in purchases )
		{
			if ( !purchase.ValidBounds() ) return Reject();
			var first = new WorldLand.Point( purchase.FirstColumn, purchase.FirstRow );
			var last = new WorldLand.Point( purchase.LastColumn, purchase.LastRow );
			if ( SnapLand( _landOrigin + new Vector2I(first.Y,first.X) ) != first ||
				SnapLand( _landOrigin + new Vector2I(last.Y,last.X) ) != last ) return Reject();
			var selection = new WorldLand.Selection( first, last );
			if ( !QuoteLand( selection, int.MaxValue ).Accepted ) return Reject();
			int before = _ownedCells.Count;
			rail = ExtendLand( selection );
			if ( _ownedCells.Count == before ) return Reject();
		}
		_landPurchases.Clear();
		_landPurchases.AddRange( purchases );
		ApplyLandPerimeter( rail );
		return true;
	}

	/// <summary>The rail round the owned cells, from one side of the gate to the other.</summary>
	private List<Vector2I> TraceFence()
	{
		var gate = HoardingLine( _landLevel! );
		var edges = new Dictionary<(Vector2I, Vector2I), Vector2I>();
		static (Vector2I, Vector2I) Edge( Vector2I a, Vector2I b ) => a < b ? (a, b) : (b, a);
		foreach ( var cell in _ownedCells )
		{
			var ring = new[] { cell, cell + new Vector2I( 1, 0 ), cell + Vector2I.One, cell + new Vector2I( 0, 1 ) };
			for ( int i = 0; i < 4; i++ )
			{
				var edge = Edge( ring[i], ring[(i + 1) % 4] );
				if ( !edges.Remove( edge ) )
					edges.Add( edge, cell );
			}
		}
		for ( var at = gate[^1]; at != gate[0]; )
		{
			var next = at + (gate[0] - at).Sign();
			edges.Remove( Edge( at, next ) );
			at = next;
		}

		var line = new List<Vector2I> { gate[0] };
		Vector2I? block = null;
		while ( line[^1] != gate[^1] )
		{
			var at = line[^1];
			var open = new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down }
				.Select( step => at + step )
				.Where( next => edges.ContainsKey( Edge( at, next ) ) ).ToList();
			if ( open.Count == 0 )
				break;
			// Where two cells only touch at a corner, stay round the same one.
			var to = open.FirstOrDefault( next => edges[Edge( at, next )] == block, open[0] );
			if ( line.Count == 1 && open.Contains( at + (gate[1] - at).Sign() ) )
				to = at + (gate[1] - at).Sign();
			block = edges[Edge( at, to )];
			edges.Remove( Edge( at, to ) );
			line.Add( to );
		}
		return Pieces( line );
	}

	// One 2x2 piece every two tiles along each side; an odd side overlaps its last two.
	private static List<Vector2I> Pieces( List<Vector2I> rail )
	{
		var pieces = new List<Vector2I> { rail[0] };
		for ( int i = 1; i < rail.Count; i++ )
		{
			bool corner = i == rail.Count - 1 || rail[i] - rail[i - 1] != rail[i + 1] - rail[i];
			if ( corner || (rail[i] - pieces[^1]).LengthSquared() >= HoardingBlock * HoardingBlock )
				pieces.Add( rail[i] );
		}
		return pieces;
	}
}
