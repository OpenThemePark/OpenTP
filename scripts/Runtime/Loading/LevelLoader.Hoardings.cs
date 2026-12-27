using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The park fence of the four Theme Park World themes, which marks the land owned.
/// Game.exe (Inc) has no HoardingClicks reader; this follows World's tp.exe:
/// piece table 00763608, neighbour-mask table 00762ff0, chooser 0053a540 and
/// placer 00522f20. See docs/decompile/subsystem-parkmap.md.
/// </summary>
public partial class LevelLoader
{
	/// <summary>One piece covers 2x2 tiles; every shipped click is even.</summary>
	private const int HoardingBlock = 2;

	// Neighbour bits, +y being tile row tx+ (world -Z) and +x tile column ty+.
	private const int FenceNorth = 0x01, FenceEast = 0x04, FenceSouth = 0x10, FenceWest = 0x40;

	/// <summary>The corner of the clicks' own frame: tile (row, column).</summary>
	private Vector2I HoardingAnchor( TpiLevelInfo level )
	{
		// Entrance B + (3,0): three columns along, on the entrance's own row. The
		// original anchors its clicks so (005d7a70, 00677cf0 in Game.exe).
		var entrance = level.FixedItems;
		return new Vector2I( entrance.EntranceBY, entrance.EntranceBX + 3 );
	}

	/// <summary>The fence line, one point per piece: X column offset, Y row offset.</summary>
	private static List<Vector2I> HoardingLine( TpiLevelInfo level )
	{
		var line = new List<Vector2I>();
		// SamLoader.ParseHoardings stores the file's Y in X and its X in Y.
		foreach ( var click in level.HoardingClicks )
		{
			if ( click.X == 512 && click.Y == 512 ) break;
			var next = new Vector2I( click.Y, click.X );
			if ( line.Count == 0 )
				line.Add( next );
			while ( line[^1] != next )
			{
				var left = next - line[^1];
				line.Add( line[^1] + (left.X != 0
					? new Vector2I( Math.Sign( left.X ) * HoardingBlock, 0 )
					: new Vector2I( 0, Math.Sign( left.Y ) * HoardingBlock )) );
			}
		}
		return line;
	}

	/// <summary>Tiles inside the fence, closed across the gate.</summary>
	private IEnumerable<Vector2I> HoardedTiles( TpiLevelInfo level, IEnumerable<Vector2I> tiles, int bbMinTx, int bbMinTy )
	{
		var anchor = HoardingAnchor( level );
		var line = HoardingLine( level );
		foreach ( var tile in tiles )
		{
			// Tile centre against the rail, which runs through the middle of its blocks.
			// Level files count from the park's first cell, tiles from the map's.
			float x = tile.Y - bbMinTy - anchor.Y + 0.5f - 1, y = tile.X - bbMinTx - anchor.X + 0.5f - 1;
			bool inside = false;
			var previous = line[^1];
			foreach ( var point in line )
			{
				if ( (point.Y > y) != (previous.Y > y) && point.X > x )
					inside = !inside;
				previous = point;
			}
			if ( inside )
				yield return tile;
		}
	}

	/// <summary>
	/// The entrance esplanade, road and gate, which stay lit: the cells without
	/// floor (terrain flag 0x1) joined to the entrance on the park's first row.
	/// </summary>
	private static HashSet<Vector2I> Forecourt( TpiLevelInfo level, OpenTP.TerrainHeightField heights,
		int bbMinTx, int bbMaxTx, int bbMinTy, int bbMaxTy )
	{
		var found = new HashSet<Vector2I>();
		var open = new Queue<Vector2I>();
		open.Enqueue( new Vector2I( bbMinTx, bbMinTy + level.FixedItems.EntranceBX ) );
		while ( open.TryDequeue( out var cell ) )
		{
			if ( cell.X < bbMinTx || cell.X > bbMaxTx || cell.Y < bbMinTy || cell.Y > bbMaxTy ||
				(heights.GetCellFlags( cell.Y - bbMinTy, cell.X - bbMinTx ) & 1u) == 0 || !found.Add( cell ) )
				continue;
			foreach ( var step in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down } )
				open.Enqueue( cell + step );
		}
		return found;
	}

	private static int FenceBit( Vector2I step )
		=> step.X > 0 ? FenceEast : step.X < 0 ? FenceWest : step.Y > 0 ? FenceSouth : FenceNorth;

	/// <summary>Table 00762ff0 then 00763608: the model and its quarter turn in degrees.</summary>
	private static (string Model, int Angle) HoardingPiece( int mask ) => mask switch
	{
		FenceSouth => ("ho_end1", 0),
		FenceWest => ("ho_end1", 90),
		FenceNorth => ("ho_end1", 180),
		FenceEast => ("ho_end1", 270),
		FenceNorth | FenceSouth => ("ho_fos1", 0),
		FenceEast | FenceWest => ("ho_fos1", 90),
		FenceEast | FenceSouth => ("ho_fob1", 0),
		FenceSouth | FenceWest => ("ho_fob1", 90),
		FenceNorth | FenceWest => ("ho_fob1", 180),
		FenceNorth | FenceEast => ("ho_fob1", 270),
		_ => ("ho_fos1", 0),
	};

	private readonly List<SpawnedModelInfo> _fencePieces = new();
	private (string Wad, Dictionary<string, ImageTexture> Textures, Node3D Parent) _fenceSource;

	private void LoadHoardings( string wadVfsPath, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
	{
		var textures = new Dictionary<string, ImageTexture>( terrainTex, StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in LoadTextureDir( $"{wadVfsPath}/textures" ) )
			textures[kv.Key] = kv.Value;

		var level = SamLoader.LoadLevel( $"levels/{CurrentLevel}" );
		var line = HoardingLine( level );
		if ( line.Count < 2 )
		{
			LoadWadMeshes( wadVfsPath, textures, parent, "hoardings", spawnedModels: _terrainModels );
			return;
		}

		_fenceSource = (wadVfsPath, textures, parent);
		_fencePieces.Clear();
		SpawnFence( line );
	}

	/// <summary>Replaces the fence pieces with those of <paramref name="line"/>.</summary>
	private void SpawnFence( List<Vector2I> line )
	{
		var (wadVfsPath, textures, parent) = _fenceSource;
		foreach ( var piece in _fencePieces )
		{
			_terrainModels.Remove( piece );
			piece.Instance.GetParent()?.RemoveChild( piece.Instance );
			piece.Instance.QueueFree();
		}
		_fencePieces.Clear();
		_sceneryTops = null;

		var level = SamLoader.LoadLevel( $"levels/{CurrentLevel}" );
		var anchor = HoardingAnchor( level );
		// Straight stretches swap in a variant now and then (0053a540). The original
		// draws from the game's generator; a fixed seed keeps the park repeatable.
		var random = new Random( 0 );
		int roll = 0, lastVariant = 0;
		for ( int i = 0; i < line.Count; i++ )
		{
			var incoming = i > 0 ? line[i] - line[i - 1] : Vector2I.Zero;
			var outgoing = i < line.Count - 1 ? line[i + 1] - line[i] : Vector2I.Zero;
			int mask = (incoming == Vector2I.Zero ? 0 : FenceBit( -incoming ))
				| (outgoing == Vector2I.Zero ? 0 : FenceBit( outgoing ));
			// tp.exe 0053aa1d..0053aa54 adds the opposite neighbour (004d8c00)
			// at the two gate cells. The rail meets the gate across the whole block.
			if ( i == 0 || i == line.Count - 1 )
				mask |= FenceBit( i == 0 ? -outgoing : incoming );
			var (name, angle) = HoardingPiece( mask );

			if ( incoming != Vector2I.Zero && outgoing != Vector2I.Zero )
			{
				if ( incoming == outgoing )
				{
					// Walking south or west turns the rail the other way round.
					if ( outgoing.Y > 0 || outgoing.X < 0 ) angle += 180;
					int variant = roll < 18 ? 1 : roll < 24 ? 2 : 3;
					if ( variant != lastVariant ) name = $"ho_fos{variant}";
					lastVariant = variant;
					roll = random.Next( 30 );
				}
				// A left turn (rows growing downwards) takes the inner corner.
				else if ( incoming.X * outgoing.Y - incoming.Y * outgoing.X < 0 )
					name = "ho_fob2";
			}

			string path = $"{wadVfsPath}/{name}.md2";
			if ( !_fs.FileExists( path ) )
				continue;
			var model = new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
			if ( !SpawnModel( model, $"{name}.md2", textures, parent, out var spawned ) || spawned == null )
				continue;

			// Models fill X 0..20, Z -20..0: one block. Turn about its centre.
			var tile = anchor + new Vector2I( line[i].Y, line[i].X );
			var origin = new Vector3( tile.Y * TileGrid.TileWorldSize, 0, -tile.X * TileGrid.TileWorldSize );
			var centre = new Vector3( 1, 0, -1 ) * TileGrid.TileWorldSize;
			var turn = new Vector3( 0, Mathf.DegToRad( angle ), 0 );
			var position = origin + centre - Basis.FromEuler( turn ) * centre;
			var middle = origin + centre;
			if ( TryGetTerrainHeightAtWorldXZ( middle.X, middle.Z, out float ground ) )
				position.Y = ground;

			spawned.Instance.Rotation = turn;
			spawned.Instance.Position = position;
			spawned.Instance.SetMeta( "dbg_hoarding_variant", $"{name}.md2" );
			spawned.Instance.SetMeta( "dbg_hoarding_anchor", $"{tile.X},{tile.Y}" );
			_terrainModels.Add( spawned );
			_fencePieces.Add( spawned );
		}
	}
}
