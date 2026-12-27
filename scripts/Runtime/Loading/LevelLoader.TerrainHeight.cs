using System;
using Godot;

public partial class LevelLoader
{
	private const byte BoundaryTileValue = 0x01;
	private OpenTP.TerrainHeightField? _terrainHeightField;

	private readonly record struct TerrainTileHeights(
		float Y00,
		float Y10,
		float Y01,
		float Y11,
		float CenterY,
		uint CellFlags );

	private OpenTP.TerrainHeightField? GetTerrainHeightField( string terrainWadBase )
	{
		if ( _terrainHeightField != null )
			return _terrainHeightField;

		var heightPath = $"{terrainWadBase}/base.MD2";
		if ( !_fs.FileExists( heightPath ) )
		{
			GD.PrintErr( $"[LevelLoader] Terrain heightfield missing: {heightPath}" );
			return null;
		}

		try
		{
			_terrainHeightField = OpenTP.TerrainHeightField.FromBytes( _fs.ReadAllBytes( heightPath ) );
			GD.Print(
				$"[LevelLoader] Terrain heightfield: {_terrainHeightField.Width}x{_terrainHeightField.Depth}, " +
				$"origin=({_terrainHeightField.OriginX:F1}, {_terrainHeightField.OriginZ:F1}) " +
				$"scale=({_terrainHeightField.ScaleX:F1}, {_terrainHeightField.ScaleZ:F1})" );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[LevelLoader] Terrain heightfield parse failed for '{heightPath}': {ex.Message}" );
			return null;
		}

		return _terrainHeightField;
	}

	private bool TryResolveTerrainPlayRect(
		string terrainWadBase,
		TileGrid grid,
		out int minTx,
		out int maxTx,
		out int minTy,
		out int maxTy,
		out OpenTP.TerrainHeightField? heightField )
	{
		heightField = GetTerrainHeightField( terrainWadBase );
		if ( heightField == null )
		{
			minTx = maxTx = minTy = maxTy = 0;
			return false;
		}

		if ( TryGetHeightfieldAlignedRect( grid, heightField, out minTx, out maxTx, out minTy, out maxTy ) )
			return true;

		if ( TryGetActiveMapRect( grid, out minTx, out maxTx, out minTy, out maxTy ) )
			return true;

		minTx = maxTx = minTy = maxTy = 0;
		return false;
	}

	private static bool TryGetHeightfieldAlignedRect(
		TileGrid grid,
		OpenTP.TerrainHeightField heightField,
		out int minTx,
		out int maxTx,
		out int minTy,
		out int maxTy )
	{
		minTx = maxTx = minTy = maxTy = 0;

		int rectWidthTy = heightField.Width;
		int rectHeightTx = heightField.Depth;
		if ( rectWidthTy <= 0 || rectHeightTx <= 0 ||
			 rectWidthTy > TileGrid.Height || rectHeightTx > TileGrid.Width )
		{
			return false;
		}

		int bestScore = int.MinValue;
		int bestMinTx = 0;
		int bestMinTy = 0;
		int maxMinTx = TileGrid.Width - rectHeightTx;
		int maxMinTy = TileGrid.Height - rectWidthTy;
		for ( int candidateMinTx = 0; candidateMinTx <= maxMinTx; candidateMinTx++ )
		for ( int candidateMinTy = 0; candidateMinTy <= maxMinTy; candidateMinTy++ )
		{
			int candidateMaxTx = candidateMinTx + rectHeightTx - 1;
			int candidateMaxTy = candidateMinTy + rectWidthTy - 1;
			int score = ScoreBoundaryRect( grid, candidateMinTx, candidateMaxTx, candidateMinTy, candidateMaxTy );
			if ( score > bestScore )
			{
				bestScore = score;
				bestMinTx = candidateMinTx;
				bestMinTy = candidateMinTy;
			}
		}

		int theoreticalBest = ( rectHeightTx * 2 ) + ( rectWidthTy * 2 );
		if ( bestScore <= 0 || bestScore < theoreticalBest * 0.65f )
			return false;

		minTx = bestMinTx;
		maxTx = minTx + rectHeightTx - 1;
		minTy = bestMinTy;
		maxTy = minTy + rectWidthTy - 1;
		return true;
	}

	private static int ScoreBoundaryRect( TileGrid grid, int minTx, int maxTx, int minTy, int maxTy )
	{
		int score = 0;
		for ( int tx = minTx; tx <= maxTx; tx++ )
		{
			if ( ( grid.GetRaw( tx, minTy ) & 0x7f ) == BoundaryTileValue )
				score++;
			if ( ( grid.GetRaw( tx, maxTy ) & 0x7f ) == BoundaryTileValue )
				score++;
		}

		for ( int ty = minTy; ty <= maxTy; ty++ )
		{
			if ( ( grid.GetRaw( minTx, ty ) & 0x7f ) == BoundaryTileValue )
				score++;
			if ( ( grid.GetRaw( maxTx, ty ) & 0x7f ) == BoundaryTileValue )
				score++;
		}

		return score;
	}

	private static bool TryGetTerrainTileHeights(
		OpenTP.TerrainHeightField heightField,
		int bbMinTx,
		int bbMinTy,
		int tx,
		int ty,
		out TerrainTileHeights heights )
	{
		int col = ty - bbMinTy;
		int row = tx - bbMinTx;
		if ( col < 0 || row < 0 || col >= heightField.Width || row >= heightField.Depth )
		{
			heights = default;
			return false;
		}

		heightField.GetTileCornerHeights( col, row, out float y00, out float y10, out float y01, out float y11 );
		heights = new TerrainTileHeights(
			y00,
			y10,
			y01,
			y11,
			heightField.GetTileCenterHeight( col, row ),
			heightField.GetCellFlags( col, row ) );
		return true;
	}

#if DEBUG
	// Read-only geometry probe for the Godot replay. GDScript cannot bind the out parameter below.
	public float DebugGroundClearance( Vector3 world )
		=> TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float height ) ? world.Y - height : float.NaN;
#endif

	public bool TryGetTerrainHeightAtWorldXZ( float worldX, float worldZ, out float worldY )
	{
		worldY = 0f;
		if ( _terrainHeightField == null )
			return false;

		const float tileSize = TileGrid.TileWorldSize;
		var inverse = GlobalTransform.AffineInverse();
		var local = inverse * new Vector3( worldX, 0f, worldZ );
		var relativeTile = OpenTP.Simulation.World.ParkMapTransform.WorldToRelativeTile( local.X, local.Z, tileSize );
		float sampleTx = relativeTile.MapX;
		float sampleTy = relativeTile.MapY;
		if ( float.IsNaN( sampleTy ) || float.IsNaN( sampleTx ) )
			return false;

		int relativeTy = Mathf.Clamp( Mathf.FloorToInt( sampleTy ), 0, _terrainHeightField.Width - 1 );
		int relativeTx = Mathf.Clamp( Mathf.FloorToInt( sampleTx ), 0, _terrainHeightField.Depth - 1 );
		int ty = _bbMinTy + relativeTy;
		int tx = _bbMinTx + relativeTx;
		if ( !TryGetTerrainTileHeights( _terrainHeightField, _bbMinTx, _bbMinTy, tx, ty, out var heights ) )
			return false;

		float fx = Mathf.Clamp( sampleTy - relativeTy, 0f, 1f );
		float fz = Mathf.Clamp( sampleTx - relativeTx, 0f, 1f );
		float yTop = Mathf.Lerp( heights.Y00, heights.Y10, fx );
		float yBottom = Mathf.Lerp( heights.Y01, heights.Y11, fx );
		float localY = Mathf.Lerp( yTop, yBottom, fz );
		worldY = ( GlobalTransform * new Vector3( local.X, localY, local.Z ) ).Y;
		return true;
	}

	/// <summary>The play rectangle of the loaded park and which of its tiles are park land.</summary>
	internal bool TryGetParkGround( out int minColumn, out int minRow, out int columns, out int rows,
		out System.Func<int, int, bool> inPark )
	{
		var field = _terrainHeightField;
		int column0 = minColumn = _bbMinTx, row0 = minRow = _bbMinTy;
		columns = _bbMaxTx - _bbMinTx + 1;
		rows = _bbMaxTy - _bbMinTy + 1;
		// Cell flag 1 marks the ground outside the park.
		inPark = ( tx, ty ) => field != null && ty - row0 >= 0 && ty - row0 < field.Width &&
			tx - column0 >= 0 && tx - column0 < field.Depth && (field.GetCellFlags( ty - row0, tx - column0 ) & 1) == 0;
		return field != null;
	}
}
