using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// "Buy Land" (features/ground, Info.Id 101) of the World themes: a selection
/// rectangle, free to the tile and at least 8x8, at Costs.MapCell for every cell
/// it adds. The minimum comes from play of the original; that the rectangle must
/// touch owned land is OpenTPI's own rule. Neither is read in tp.exe yet.
/// </summary>
public partial class LevelLoader
{
	private const int LandMinimumSide = 8;

	// Cells of the fence's frame: X counts columns, Y rows, from its anchor.
	private readonly HashSet<Vector2I> _ownedCells = new();
	private readonly HashSet<Vector2I> _landLocks = new();
	private readonly HashSet<Vector2I> _landNotForSale = new();
	private readonly Dictionary<Vector2I, FloorQuad> _coverQuads = new();
	private TpiLevelInfo? _landLevel;
	private Vector2I _landOrigin, _landEnd;

	/// <summary>Records what the park owns at load: the blocks inside its fence.</summary>
	private void InitializeLand( TpiLevelInfo level, IEnumerable<Vector2I> outside, IEnumerable<Vector2I> forecourt,
		int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy )
	{
		_landLevel = level;
		_landOrigin = new Vector2I( bbMinTx, bbMinTy );
		_landEnd = new Vector2I( bbMaxTx, bbMaxTy );
		_landLocks.UnionWith( outside );
		_landNotForSale.UnionWith( forecourt );
		var all = EnumerateFloorCandidateCoords( bbMinTx, bbMaxTx, bbMinTy, bbMaxTy ).ToArray();
		foreach ( var cell in HoardedTiles( level, all, bbMinTx, bbMinTy ) )
			_ownedCells.Add( CellOf( cell ) );
	}

	private void ResetLand()
	{
		_sceneryTops = null;
		_landLevel = null;
		_ownedCells.Clear();
		_landLocks.Clear();
		_landNotForSale.Clear();
		_coverQuads.Clear();
		_fencePieces.Clear();
	}

	private Vector2I CellOf( Vector2I tile )
	{
		var from = tile - _landOrigin - HoardingAnchor( _landLevel! ) - Vector2I.One;
		return new Vector2I( from.Y, from.X );
	}

	/// <summary>
	/// The selection between two positions of the 2x2 cursor, each named by its
	/// lowest tile; the cursor slides over the grid one tile at a time.
	/// </summary>
	public Godot.Collections.Array<Vector2I> LandRectangle( Vector2I a, Vector2I b )
	{
		var tiles = new Godot.Collections.Array<Vector2I>();
		for ( int x = Math.Min( a.X, b.X ); x <= Math.Max( a.X, b.X ) + 1; x++ )
			for ( int y = Math.Min( a.Y, b.Y ); y <= Math.Max( a.Y, b.Y ) + 1; y++ )
				tiles.Add( new Vector2I( x, y ) );
		return tiles;
	}

	// What the selection would add: nothing owned, off the park or on the forecourt.
	private List<Vector2I> LandAdded( Vector2I a, Vector2I b )
		=> _landLevel == null ? new() : LandRectangle( a, b )
			.Where( cell => _landLocks.Contains( cell ) && !_landNotForSale.Contains( cell ) ).ToList();

	public int LandCellPrice => Finance?.Tuning.Costs.MapCell ?? 0;

	public bool CanBuyLand( Vector2I a, Vector2I b )
	{
		var size = (b - a).Abs() + new Vector2I( 2, 2 );
		if ( size.X < LandMinimumSide || size.Y < LandMinimumSide )
			return false;
		var added = LandAdded( a, b );
		return added.Count > 0
			&& added.Any( tile => new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down }
				.Any( step => _ownedCells.Contains( CellOf( tile ) + step ) ) )
			&& (Finance?.CanAfford( added.Count * LandCellPrice ) ?? true);
	}

	public bool BuyLand( Vector2I a, Vector2I b )
	{
		if ( !CanBuyLand( a, b ) )
			return false;
		var cells = LandAdded( a, b );
		foreach ( var cell in cells )
			_ownedCells.Add( CellOf( cell ) );
		_landLocks.ExceptWith( cells );
		if ( Finance is { } finance )
			finance.PayTiles( cells.Count, finance.Tuning.Costs.MapCell );
		_terrainModule.SetLockedHoardingTiles( _landLocks );
		ApplyParkLockBrightnessMask( _landLocks, Array.Empty<Vector2I>(), Array.Empty<Vector2I>() );
		ApplyTerrainBrightnessMask( preservePose: true );
		ShadeFloor( cells, FloorTileBrightness );
		SpawnFence( TraceFence() );
		return true;
	}

	/// <summary>Sets the light of single floor tiles through their vertex colours.</summary>
	private void ShadeFloor( IEnumerable<Vector2I> cells, float light )
	{
		var quads = new List<FloorQuad>();
		foreach ( var cell in cells )
		{
			if ( _floorQuads.TryGetValue( cell, out var quad ) ) quads.Add( quad );
			if ( _coverQuads.TryGetValue( cell, out var cover ) ) quads.Add( cover );
		}
		foreach ( var group in quads.GroupBy( quad => quad.Instance ) )
		{
			var mesh = (ArrayMesh)group.Key.Mesh;
			var arrays = mesh.SurfaceGetArrays( 0 );
			var colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
			foreach ( var quad in group )
				for ( int i = 0; i < 5; i++ )
					colors[quad.FirstVertex + i] = new Color( light, light, light );
			arrays[(int)Mesh.ArrayType.Color] = colors;
			mesh.ClearSurfaces();
			mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, arrays );
		}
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
