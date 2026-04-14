using Godot;
using System;
using System.Collections.Generic;
using System.Text;

public partial class LevelLoader
{
	private const float PathTileLiftY = 0.08f;

	private TileGrid? _tileGrid;
	private Node3D? _pathTilesNode;
	private readonly Dictionary<Vector2I, MeshInstance3D> _pathTilesByMapCoord = new();
	private PathTextureTable? _pathTextureTable;
	private readonly HashSet<byte> _loggedUnhandledPathTopologies = new();

	public int PlacePathTiles( IReadOnlyList<Vector2I> coords )
	{
		if ( _tileGrid == null || coords.Count == 0 )
			return 0;

		int placed = 0;
		var dirty = new HashSet<Vector2I>();
		foreach ( var coord in coords )
		{
			bool alreadyPath = _tileGrid.IsPath( coord.X, coord.Y );
			if ( _tileGrid.PlacePath( coord.X, coord.Y ) || alreadyPath )
			{
				if ( !alreadyPath )
					placed++;
				AddDirtyPathTileSet( dirty, coord );
			}
		}

		RefreshPathTiles( dirty );
		return placed;
	}

	public int DestroyPlacedContentInRect( Vector2I a, Vector2I b )
	{
		if ( _tileGrid == null )
			return 0;

		int minX = Mathf.Min( a.X, b.X );
		int maxX = Mathf.Max( a.X, b.X );
		int minY = Mathf.Min( a.Y, b.Y );
		int maxY = Mathf.Max( a.Y, b.Y );
		int removed = 0;
		var dirty = new HashSet<Vector2I>();

		for ( int y = minY; y <= maxY; y++ )
		for ( int x = minX; x <= maxX; x++ )
		{
			if ( !_tileGrid.RemovePath( x, y ) )
				continue;

			removed++;
			AddDirtyPathTileSet( dirty, new Vector2I( x, y ) );
		}

		RefreshPathTiles( dirty );
		return removed;
	}

	private void InitializePathTiles( string terrainWadBase, Node3D parent )
	{
		_pathTilesByMapCoord.Clear();
		_pathTextureTable = PathTextureTable.Load( CurrentLevel );

		_pathTilesNode = new Node3D { Name = "paths" };
		parent.AddChild( _pathTilesNode );

		if ( _tileGrid == null || _pathTextureTable == null )
			return;

		for ( int ty = _bbMinTy; ty <= _bbMaxTy; ty++ )
		for ( int tx = _bbMinTx; tx <= _bbMaxTx; tx++ )
		{
			if ( _tileGrid.IsPath( tx, ty ) )
				RefreshPathTileVisual( tx, ty );
		}
	}

	private void RefreshPathTiles( IEnumerable<Vector2I> dirtyCoords )
	{
		foreach ( var coord in dirtyCoords )
			RefreshPathTileVisual( coord.X, coord.Y );
	}

	private void RefreshPathTileVisual( int tx, int ty )
	{
		var coord = new Vector2I( tx, ty );
		if ( _pathTilesNode == null || _tileGrid == null || _pathTextureTable == null )
			return;

		if ( !_tileGrid.IsPath( tx, ty ) )
		{
			if ( _pathTilesByMapCoord.TryGetValue( coord, out var oldTile ) && GodotObject.IsInstanceValid( oldTile ) )
				oldTile.QueueFree();
			_pathTilesByMapCoord.Remove( coord );
			return;
		}

		if ( !_floorTilesByMapCoord.TryGetValue( coord, out var floorTile ) || !GodotObject.IsInstanceValid( floorTile ) )
			return;

		float visualY = TryGetFloorTileVisualY( floorTile, out float floorY ) ? floorY + PathTileLiftY : PathTileLiftY;
		int relativeTx = tx - _bbMinTx;
		int relativeTy = ty - _bbMinTy;
		const float ts = TileGrid.TileWorldSize;
		float x0 = relativeTy * ts;
		float x1 = x0 + ts;
		float z0 = -( relativeTx * ts );
		float z1 = z0 - ts;
		var mesh = BuildFloorTileMesh( x0, x1, z0, z1, visualY, visualY, visualY, visualY );
		if ( mesh == null )
			return;

		var resolvedTexture = _pathTextureTable.ResolveTexture(
			ResolvePathVisualSelection( tx, ty ),
			tx,
			ty );
		if ( resolvedTexture.Material == null )
			return;

		if ( !_pathTilesByMapCoord.TryGetValue( coord, out var pathTile ) || !GodotObject.IsInstanceValid( pathTile ) )
		{
			pathTile = new MeshInstance3D
			{
				Name = $"path_{tx}_{ty}",
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			};
			_pathTilesNode.AddChild( pathTile );
			_pathTilesByMapCoord[coord] = pathTile;
		}

		pathTile.Name = $"path_{tx}_{ty}_{resolvedTexture.TextureSuffix}";
		pathTile.Mesh = mesh;
		pathTile.SetSurfaceOverrideMaterial( 0, resolvedTexture.Material );
		pathTile.SetMeta( "dbg_path_map_x", tx );
		pathTile.SetMeta( "dbg_path_map_y", ty );
		pathTile.SetMeta( "dbg_path_texture_suffix", resolvedTexture.TextureSuffix );
	}

	private PathVisualSelection ResolvePathVisualSelection( int tx, int ty )
	{
		var signature = GetPathNeighbourSignature( tx, ty );
		if ( TryResolveExactPathVisualSelection( signature, out var selection ) )
			return selection;

		if ( TryResolveDiagonalTolerantPathVisualSelection( signature, out selection ) )
			return selection;

		if ( ShouldLogUnhandledPathTopology( signature ) && _loggedUnhandledPathTopologies.Add( signature.Bits ) )
			GD.Print( $"[LevelLoader] Unhandled PathTex topology 0x{signature.Bits:X2} on {CurrentLevel} at ({tx},{ty}); falling back to cardinal shape" );

		return ResolveCardinalFallbackPathVisualSelection( signature );
	}

	private PathNeighbourSignature GetPathNeighbourSignature( int tx, int ty )
	{
		return new PathNeighbourSignature(
			North: IsPathConnectionTile( tx, ty - 1 ),
			NorthEast: IsDiagonalPathTile( tx + 1, ty - 1 ),
			East: IsPathConnectionTile( tx + 1, ty ),
			SouthEast: IsDiagonalPathTile( tx + 1, ty + 1 ),
			South: IsPathConnectionTile( tx, ty + 1 ),
			SouthWest: IsDiagonalPathTile( tx - 1, ty + 1 ),
			West: IsPathConnectionTile( tx - 1, ty ),
			NorthWest: IsDiagonalPathTile( tx - 1, ty - 1 ) );
	}

	private bool TryResolveExactPathVisualSelection( PathNeighbourSignature signature, out PathVisualSelection selection )
	{
		foreach ( var candidate in ExactPathVisualCandidates )
		{
			if ( TryMatchRotatedSignature( candidate.SignatureBits, signature.Bits, out int rotationTurns ) )
			{
				selection = new PathVisualSelection( candidate.Family, rotationTurns );
				return true;
			}
		}

		selection = default;
		return false;
	}

	private static bool TryResolveDiagonalTolerantPathVisualSelection( PathNeighbourSignature signature, out PathVisualSelection selection )
	{
		if ( signature.EdgeCount == 1 )
		{
			selection = new PathVisualSelection( PathTextureFamily.DeadEnd, GetDeadEndRotation( signature ) );
			return true;
		}

		if ( signature.EdgeCount == 2 )
		{
			if ( signature.North && signature.South )
			{
				selection = new PathVisualSelection( PathTextureFamily.Straight, 0 );
				return true;
			}

			if ( signature.East && signature.West )
			{
				selection = new PathVisualSelection( PathTextureFamily.Straight, 1 );
				return true;
			}
		}

		selection = default;
		return false;
	}

	private static bool ShouldLogUnhandledPathTopology( PathNeighbourSignature signature )
	{
		return signature.EdgeCount >= 3;
	}

	private static bool TryMatchRotatedSignature( byte baseBits, byte liveBits, out int rotationTurns )
	{
		byte rotated = baseBits;
		for ( int turns = 0; turns < 4; turns++ )
		{
			if ( rotated == liveBits )
			{
				rotationTurns = turns;
				return true;
			}

			rotated = RotateSignatureClockwise( rotated );
		}

		rotationTurns = 0;
		return false;
	}

	private static byte RotateSignatureClockwise( byte bits )
	{
		byte rotated = 0;
		if ( ( bits & PathNorth ) != 0 ) rotated |= PathEast;
		if ( ( bits & PathNorthEast ) != 0 ) rotated |= PathSouthEast;
		if ( ( bits & PathEast ) != 0 ) rotated |= PathSouth;
		if ( ( bits & PathSouthEast ) != 0 ) rotated |= PathSouthWest;
		if ( ( bits & PathSouth ) != 0 ) rotated |= PathWest;
		if ( ( bits & PathSouthWest ) != 0 ) rotated |= PathNorthWest;
		if ( ( bits & PathWest ) != 0 ) rotated |= PathNorth;
		if ( ( bits & PathNorthWest ) != 0 ) rotated |= PathNorthEast;
		return rotated;
	}

	private static PathVisualSelection ResolveCardinalFallbackPathVisualSelection( PathNeighbourSignature signature )
	{
		int edges = signature.EdgeCount;
		if ( edges <= 0 )
			return new PathVisualSelection( PathTextureFamily.Isolated, 0 );
		if ( edges == 1 )
			return new PathVisualSelection( PathTextureFamily.DeadEnd, GetDeadEndRotation( signature ) );
		if ( edges == 2 )
		{
			if ( signature.North && signature.South )
				return new PathVisualSelection( PathTextureFamily.Straight, 0 );
			if ( signature.East && signature.West )
				return new PathVisualSelection( PathTextureFamily.Straight, 1 );
			return new PathVisualSelection( PathTextureFamily.CornerRound, GetCornerRotation( signature ) );
		}
		if ( edges == 3 )
			return new PathVisualSelection( PathTextureFamily.TJunctionPlain, GetTJunctionRotationFromMissingEdge( signature ) );

		return new PathVisualSelection( PathTextureFamily.CrossPlain, 0 );
	}

	private static int GetDeadEndRotation( PathNeighbourSignature signature )
	{
		if ( signature.North ) return 0;
		if ( signature.East ) return 1;
		if ( signature.South ) return 2;
		if ( signature.West ) return 3;
		return 0;
	}

	private static int GetCornerRotation( PathNeighbourSignature signature )
	{
		if ( signature.North && signature.East ) return 0;
		if ( signature.East && signature.South ) return 1;
		if ( signature.South && signature.West ) return 2;
		if ( signature.West && signature.North ) return 3;
		return 0;
	}

	private static int GetTJunctionRotationFromMissingEdge( PathNeighbourSignature signature )
	{
		if ( !signature.West ) return 2;
		if ( !signature.North ) return 1;
		if ( !signature.East ) return 0;
		if ( !signature.South ) return 3;
		return 0;
	}

	private bool IsPathConnectionTile( int tx, int ty )
	{
		return _tileGrid != null &&
		       ( _tileGrid.IsPath( tx, ty ) || _tileGrid.IsEntrance( tx, ty ) );
	}

	private bool IsDiagonalPathTile( int tx, int ty )
	{
		return _tileGrid != null && _tileGrid.IsPath( tx, ty );
	}

	private static void AddDirtyPathTileSet( HashSet<Vector2I> dirty, Vector2I coord )
	{
		dirty.Add( coord );
		dirty.Add( new Vector2I( coord.X, coord.Y - 1 ) );
		dirty.Add( new Vector2I( coord.X + 1, coord.Y - 1 ) );
		dirty.Add( new Vector2I( coord.X + 1, coord.Y ) );
		dirty.Add( new Vector2I( coord.X + 1, coord.Y + 1 ) );
		dirty.Add( new Vector2I( coord.X, coord.Y + 1 ) );
		dirty.Add( new Vector2I( coord.X - 1, coord.Y + 1 ) );
		dirty.Add( new Vector2I( coord.X - 1, coord.Y ) );
		dirty.Add( new Vector2I( coord.X - 1, coord.Y - 1 ) );
	}

	private const byte PathNorth = 1 << 0;
	private const byte PathNorthEast = 1 << 1;
	private const byte PathEast = 1 << 2;
	private const byte PathSouthEast = 1 << 3;
	private const byte PathSouth = 1 << 4;
	private const byte PathSouthWest = 1 << 5;
	private const byte PathWest = 1 << 6;
	private const byte PathNorthWest = 1 << 7;

	private static readonly ExactPathVisualCandidate[] ExactPathVisualCandidates =
	{
		new( PathTextureFamily.Isolated, Signature() ),
		new( PathTextureFamily.DeadEnd, Signature( n: true ) ),
		new( PathTextureFamily.Straight, Signature( n: true, s: true ) ),
		new( PathTextureFamily.CornerRound, Signature( n: true, e: true ) ),
		new( PathTextureFamily.TJunctionPlain, Signature( n: true, e: true, s: true ) ),
		new( PathTextureFamily.CrossPlain, Signature( n: true, e: true, s: true, w: true ) ),
		new( PathTextureFamily.TJunctionTwoDiags, Signature( n: true, e: true, w: true, ne: true, nw: true ) ),
		new( PathTextureFamily.TJunctionOneDiagRight, Signature( n: true, ne: true, e: true, s: true ) ),
		new( PathTextureFamily.CrossOneDiag, Signature( n: true, e: true, s: true, w: true, sw: true ) ),
		new( PathTextureFamily.Edge, Signature( n: true, ne: true, e: true, se: true, s: true ) ),
		new( PathTextureFamily.InnerCornerThreeDiags, Signature( n: true, ne: true, e: true, se: true, s: true, w: true, nw: true ) ),
		new( PathTextureFamily.InnerCornerOppositeDiags, Signature( n: true, e: true, s: true, w: true, se: true, nw: true ) ),
		new( PathTextureFamily.CenterFull, Signature( n: true, ne: true, e: true, se: true, s: true, sw: true, w: true, nw: true ) ),
		new( PathTextureFamily.TJunctionOneDiagLeft, Signature( n: true, s: true, w: true, nw: true ) ),
	};

	private static byte Signature(
		bool n = false,
		bool ne = false,
		bool e = false,
		bool se = false,
		bool s = false,
		bool sw = false,
		bool w = false,
		bool nw = false )
	{
		byte bits = 0;
		if ( n ) bits |= PathNorth;
		if ( ne ) bits |= PathNorthEast;
		if ( e ) bits |= PathEast;
		if ( se ) bits |= PathSouthEast;
		if ( s ) bits |= PathSouth;
		if ( sw ) bits |= PathSouthWest;
		if ( w ) bits |= PathWest;
		if ( nw ) bits |= PathNorthWest;
		return bits;
	}

	private enum PathTextureFamily
	{
		Isolated,
		DeadEnd,
		Straight,
		CornerRound,
		TJunctionPlain,
		CrossPlain,
		TJunctionTwoDiags,
		TJunctionOneDiagRight,
		TJunctionOneDiagLeft,
		CrossOneDiag,
		Edge,
		InnerCornerThreeDiags,
		InnerCornerOppositeDiags,
		CenterFull,
	}

	private readonly record struct PathVisualSelection( PathTextureFamily Family, int RotationTurns );
	private readonly record struct ExactPathVisualCandidate( PathTextureFamily Family, byte SignatureBits );

	private readonly record struct PathNeighbourSignature(
		bool North,
		bool NorthEast,
		bool East,
		bool SouthEast,
		bool South,
		bool SouthWest,
		bool West,
		bool NorthWest )
	{
		public int EdgeCount =>
			( North ? 1 : 0 ) +
			( East ? 1 : 0 ) +
			( South ? 1 : 0 ) +
			( West ? 1 : 0 );

		public byte Bits
		{
			get
			{
				byte bits = 0;
				if ( North ) bits |= PathNorth;
				if ( NorthEast ) bits |= PathNorthEast;
				if ( East ) bits |= PathEast;
				if ( SouthEast ) bits |= PathSouthEast;
				if ( South ) bits |= PathSouth;
				if ( SouthWest ) bits |= PathSouthWest;
				if ( West ) bits |= PathWest;
				if ( NorthWest ) bits |= PathNorthWest;
				return bits;
			}
		}
	}

	private sealed class PathTextureTable
	{
		private readonly string _levelName;
		private readonly ImageTexture?[] _textures = new ImageTexture?[22];
		private readonly string?[] _textureNames = new string?[22];
		private readonly Dictionary<long, ShaderMaterial> _materialCache = new();

		private PathTextureTable( string levelName )
		{
			_levelName = levelName;
		}

		public ResolvedPathTexture ResolveTexture( PathVisualSelection selection, int tx, int ty )
		{
			int index = ResolveTextureIndex( selection.Family, tx, ty );
			if ( index < 0 || index >= _textures.Length )
				return new ResolvedPathTexture( null, "missing" );

			var texture = _textures[index];
			if ( texture == null )
			{
				if ( _textures[0] == null )
					return new ResolvedPathTexture( null, "missing" );

				return new ResolvedPathTexture(
					GetOrCreateMaterial( 0, _textures[0]!, selection.Family, selection.RotationTurns ),
					GetTextureSuffix( 0 ) );
			}

			return new ResolvedPathTexture(
				GetOrCreateMaterial( index, texture, selection.Family, selection.RotationTurns ),
				GetTextureSuffix( index ) );
		}

		public static PathTextureTable? Load( string levelName )
		{
			if ( string.IsNullOrWhiteSpace( levelName ) )
				return null;

			string? tctPath = ResolveTctPath( levelName );
			if ( tctPath == null )
			{
				GD.PrintErr( $"[LevelLoader] Missing .tct path table for level '{levelName}'" );
				return null;
			}

			var bytes = OpenTPW.Common.GlobalNamespace.FileSystem.ReadAllBytes( tctPath );
			var text = Encoding.ASCII.GetString( bytes );
			var entries = ParseSectionEntries( text, "PathTex" );
			if ( entries.Count == 0 )
			{
				GD.PrintErr( $"[LevelLoader] No PathTex section found in {tctPath}" );
				return null;
			}

			var table = new PathTextureTable( levelName );
			for ( int index = 0; index < table._textures.Length; index++ )
			{
				if ( !entries.TryGetValue( index, out var fileName ) )
					continue;

				var texture = TryLoadPathTexture( levelName, fileName );
				if ( texture == null )
					continue;

				table._textures[index] = texture;
				table._textureNames[index] = fileName;
			}

			return table;
		}

		private static string? ResolveTctPath( string levelName )
		{
			var fs = OpenTPW.Common.GlobalNamespace.FileSystem;
			var capitalized = levelName.Length > 0
				? char.ToUpperInvariant( levelName[0] ) + levelName[1..]
				: levelName;
			foreach ( var candidate in new[]
			{
				$"levels/{levelName}/terrain/{levelName}.tct",
				$"levels/{levelName}/terrain/{capitalized}.tct",
				$"terrain/{levelName}.tct",
			} )
			{
				if ( fs.FileExists( candidate ) )
					return candidate;
			}

			return null;
		}

		private static Dictionary<int, string> ParseSectionEntries( string text, string sectionName )
		{
			var result = new Dictionary<int, string>();
			string? activeSection = null;
			foreach ( var rawLine in text.Split( '\n' ) )
			{
				var line = rawLine.Trim();
				if ( line.Length == 0 || line.StartsWith( "#" ) )
					continue;

				if ( !char.IsDigit( line[0] ) )
				{
					activeSection = line;
					continue;
				}

				if ( !string.Equals( activeSection, sectionName, StringComparison.OrdinalIgnoreCase ) )
					continue;

				var parts = line.Split( '\t', StringSplitOptions.RemoveEmptyEntries );
				if ( parts.Length < 2 )
					parts = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );

				if ( parts.Length < 2 || !int.TryParse( parts[0], out int index ) )
					continue;

				result[index] = parts[1].Trim();
			}

			return result;
		}

		private static ImageTexture? TryLoadPathTexture( string levelName, string fileName )
		{
			foreach ( var candidate in new[]
			{
				$"levels/{levelName}/terrain.wad/pathtex/{fileName}",
				$"levels/{levelName}/terrain/pathtex/{fileName}",
			} )
			{
				if ( !TpiLoader.TextureExists( candidate ) )
					continue;

				var texture = TpiLoader.LoadTexture( candidate );
				if ( texture != null )
					return texture;
			}

			return null;
		}

		private static ShaderMaterial CreatePathTileMaterial( ImageTexture texture )
		{
			var material = new ShaderMaterial { Shader = TerrainShader };
			material.SetShaderParameter( "Color", texture );
			material.SetShaderParameter( "RotateTexture180", true );
			material.SetShaderParameter( "FlipTextureHorizontal", false );
			material.SetShaderParameter( "RotateQuarterTurns", 0 );
			material.SetShaderParameter( "HoverBrightness", 1.0f );
			material.SetShaderParameter( "TileBrightness", 1.0f );
			return material;
		}

		private int ResolveTextureIndex( PathTextureFamily family, int tx, int ty )
		{
			return family switch
			{
				PathTextureFamily.Isolated => 0,
				PathTextureFamily.DeadEnd => 1,
				PathTextureFamily.Straight => ChooseDeterministicIndex( tx, ty, family, 2, 19 ),
				PathTextureFamily.CornerRound => ChooseDeterministicIndex( tx, ty, family, 3, 9 ),
				PathTextureFamily.TJunctionPlain => 4,
				PathTextureFamily.CrossPlain => 5,
				PathTextureFamily.TJunctionTwoDiags => 6,
				PathTextureFamily.TJunctionOneDiagRight => 7,
				PathTextureFamily.CrossOneDiag => 8,
				PathTextureFamily.Edge => ChooseDeterministicIndex( tx, ty, family, 10, 20 ),
				PathTextureFamily.InnerCornerThreeDiags => 11,
				PathTextureFamily.InnerCornerOppositeDiags => 12,
				PathTextureFamily.CenterFull => 13,
				PathTextureFamily.TJunctionOneDiagLeft => 15,
				_ => 0,
			};
		}

		private int ChooseDeterministicIndex( int tx, int ty, PathTextureFamily family, params int[] candidates )
		{
			var available = new List<int>( candidates.Length );
			foreach ( int candidate in candidates )
			{
				if ( candidate >= 0 && candidate < _textures.Length && _textures[candidate] != null )
					available.Add( candidate );
			}

			if ( available.Count == 0 )
				return 0;
			if ( available.Count == 1 )
				return available[0];

			uint hash = 2166136261u;
			foreach ( char c in _levelName )
			{
				hash ^= c;
				hash *= 16777619u;
			}
			hash ^= (uint)tx;
			hash *= 16777619u;
			hash ^= (uint)ty;
			hash *= 16777619u;
			hash ^= (uint)family;
			hash *= 16777619u;
			return available[(int)( hash % (uint)available.Count )];
		}

		private ShaderMaterial GetOrCreateMaterial( int index, ImageTexture texture, PathTextureFamily family, int rotationTurns )
		{
			bool rotateTexture180 = true;
			int finalRotationTurns = ConvertMapRotationToUvRotation( rotationTurns, family );
			if ( index == 1 )
			{
				rotateTexture180 = false;
				finalRotationTurns = ConvertMapRotationToUvRotation( rotationTurns, family );
			}

			long key = ( (long)index << 32 ) | ( (long)( rotateTexture180 ? 1 : 0 ) << 8 ) | (uint)finalRotationTurns;
			if ( _materialCache.TryGetValue( key, out var cached ) )
				return cached;

			var material = CreatePathTileMaterial( texture );
			material.SetShaderParameter( "RotateTexture180", rotateTexture180 );
			material.SetShaderParameter( "RotateQuarterTurns", finalRotationTurns );
			_materialCache[key] = material;
			return material;
		}

		private static int ConvertMapRotationToUvRotation( int rotationTurns, PathTextureFamily family )
		{
			int turns = ( rotationTurns + 1 ) & 3;
			if ( family == PathTextureFamily.TJunctionPlain )
				turns = ( turns + 2 ) & 3;
			if ( family == PathTextureFamily.CornerRound )
				turns = ( turns + 1 ) & 3;
			return turns;
		}

		private string GetTextureSuffix( int index )
		{
			string? fileName = index >= 0 && index < _textureNames.Length ? _textureNames[index] : null;
			if ( string.IsNullOrWhiteSpace( fileName ) )
				return $"idx{index}";

			return System.IO.Path.GetFileNameWithoutExtension( fileName );
		}
	}

	private readonly record struct ResolvedPathTexture( ShaderMaterial? Material, string TextureSuffix );
}
