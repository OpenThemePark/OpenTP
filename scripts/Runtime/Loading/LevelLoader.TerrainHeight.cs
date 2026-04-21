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
}
