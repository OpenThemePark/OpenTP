using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

public partial class LevelLoader
{
	private readonly record struct HoardingStepAnchor( int MapX, int MapY );
	private readonly record struct HoardingDirection( int Dx, int Dy );
	private readonly record struct HoardingArchetypeInfo( string FileName, string MeshName, Vector2 Footprint, float Height );

	private void LoadHoardings( string wadVfsPath, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
	{
		var localTex = new Dictionary<string, ImageTexture>( terrainTex, StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in LoadTextureDir( $"{wadVfsPath}/textures" ) )
			localTex[kv.Key] = kv.Value;

		if ( TryLoadHoardingsWithLayout( wadVfsPath, localTex, parent ) )
			return;

		LoadWadMeshes( wadVfsPath, localTex, parent, "hoardings", spawnedModels: _terrainModels );
	}

	private bool TryLoadHoardingsWithLayout( string wadVfsPath, Dictionary<string, ImageTexture> texCache, Node3D parent )
	{
		if ( string.IsNullOrWhiteSpace( CurrentLevel ) || _fs == null )
			return false;

		var levelInfo = SamLoader.LoadLevel( $"levels/{CurrentLevel}" );
		var clicks = levelInfo.HoardingClicks
			.Where( click => click.X != 512 || click.Y != 512 )
			.ToArray();
		if ( clicks.Length < 2 )
			return false;

		var qickloadPath = $"{wadVfsPath}/qickload.txt";
		if ( !_fs.FileExists( qickloadPath ) )
			return false;

		var meshList = _fs.ReadAllText( qickloadPath )
			.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
			.Where( entry => entry.EndsWith( ".md2", StringComparison.OrdinalIgnoreCase ) )
			.ToArray();
		if ( meshList.Length == 0 )
			return false;

		var points = clicks
			.Select( click => new Vector2I( levelInfo.FixedItemOriginX + click.X, levelInfo.FixedItemOriginY + click.Y ) )
			.ToArray();
		var anchors = BuildHoardingStepAnchors( points );
		if ( anchors.Count == 0 )
			return false;

		var archetypes = LoadHoardingArchetypes( wadVfsPath, meshList );
		var endArchetype = SelectBestHoardingArchetype(
			archetypes.Where( item => item.FileName.Contains( "end", StringComparison.OrdinalIgnoreCase ) ) );
		var bendArchetype = SelectBestHoardingArchetype(
			archetypes.Where( item => item.FileName.Contains( "fob", StringComparison.OrdinalIgnoreCase ) ),
			preferBend: true );
		var straightArchetype = SelectBestHoardingArchetype(
			archetypes.Where( item => item.FileName.Contains( "fos", StringComparison.OrdinalIgnoreCase ) ),
			preferStraight: true );
		if ( endArchetype == null || bendArchetype == null || straightArchetype == null )
			return false;

		var mapPath = $"levels/{CurrentLevel}/terrain.wad/base.map";
		if ( !_fs.FileExists( mapPath ) )
			return false;

		TileGrid grid;
		try
		{
			grid = TileGrid.FromBytes( _fs.ReadAllBytes( mapPath ) );
		}
		catch
		{
			return false;
		}

		if ( !TryGetActiveMapRect( grid, out int bbMinTx, out _, out int bbMinTy, out _ ) )
			return false;

		int spawnedCount = 0;
		for ( int anchorIndex = 0; anchorIndex < anchors.Count; anchorIndex++ )
		{
			bool isFirst = anchorIndex == 0;
			bool isLast = anchorIndex == anchors.Count - 1;
			var incoming = anchorIndex > 0 ? GetDirectionBetween( anchors[anchorIndex - 1], anchors[anchorIndex] ) : default;
			var outgoing = anchorIndex < anchors.Count - 1 ? GetDirectionBetween( anchors[anchorIndex], anchors[anchorIndex + 1] ) : default;
			bool isCorner = !isFirst && !isLast && !SameDirection( incoming, outgoing );
			var direction = isLast && !isCorner ? incoming : outgoing;

			string fileName = isFirst || isLast
				? endArchetype.Value.FileName
				: isCorner
					? bendArchetype.Value.FileName
					: straightArchetype.Value.FileName;
			string path = $"{wadVfsPath}/{fileName}";
			if ( !_fs.FileExists( path ) )
				continue;

			try
			{
				var model = new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
				if ( !SpawnModel( model, fileName, texCache, parent, out var spawned ) || spawned == null )
					continue;

				var rotation = ResolveHoardingHeading( direction, bbMinTx, bbMinTy );
				var boundsOffset = ResolveHoardingBoundsOffset( model, rotation );
				var worldOrigin = ConvertHoardingMapTileToWorldOrigin( anchors[anchorIndex].MapX, anchors[anchorIndex].MapY, bbMinTx, bbMinTy );

				spawned.Instance.Rotation = rotation;
				spawned.Instance.Position = worldOrigin + boundsOffset;
				spawned.Instance.SetMeta( "dbg_hoarding_anchor", $"{anchors[anchorIndex].MapX},{anchors[anchorIndex].MapY}" );
				spawned.Instance.SetMeta( "dbg_hoarding_kind", isFirst || isLast ? "end" : isCorner ? "corner" : "straight" );
				_terrainModels.Add( spawned );
				spawnedCount++;
			}
			catch ( Exception ex )
			{
				GD.Print( $"[LevelLoader] hoardings/{Path.GetFileNameWithoutExtension( fileName )}: layout spawn skipped: {ex.Message}" );
			}
		}

		if ( spawnedCount <= 0 )
			return false;

		GD.Print( $"[LevelLoader] hoardings: placed {spawnedCount} layout-driven mesh(es) from Hoardings.sam" );
		return true;
	}

	private static List<HoardingStepAnchor> BuildHoardingStepAnchors( IReadOnlyList<Vector2I> points )
	{
		var anchors = new List<HoardingStepAnchor>();
		for ( int pointIndex = 0; pointIndex < points.Count - 1; pointIndex++ )
		{
			var current = points[pointIndex];
			var next = points[pointIndex + 1];
			if ( current.X == next.X && current.Y == next.Y )
				continue;

			int dx = Math.Sign( next.X - current.X );
			int dy = Math.Sign( next.Y - current.Y );
			int length = Math.Abs( next.X - current.X ) + Math.Abs( next.Y - current.Y );
			for ( int step = 0; step < length; step += 2 )
			{
				anchors.Add( new HoardingStepAnchor(
					current.X + dx * step,
					current.Y + dy * step ) );
			}
		}

		return anchors;
	}

	private static HoardingDirection GetHoardingDirectionAt( IReadOnlyList<HoardingStepAnchor> anchors, int index )
	{
		if ( index < anchors.Count - 1 )
			return GetDirectionBetween( anchors[index], anchors[index + 1] );
		if ( index > 0 )
			return GetDirectionBetween( anchors[index - 1], anchors[index] );
		return new HoardingDirection( 1, 0 );
	}

	private static HoardingDirection GetDirectionBetween( HoardingStepAnchor from, HoardingStepAnchor to )
		=> new( Math.Sign( to.MapX - from.MapX ), Math.Sign( to.MapY - from.MapY ) );

	private static bool SameDirection( HoardingDirection a, HoardingDirection b )
		=> a.Dx == b.Dx && a.Dy == b.Dy;

	private static Vector3 ResolveHoardingHeading( HoardingDirection direction, int bbMinTx, int bbMinTy )
	{
		var start = ConvertHoardingMapTileToWorldOrigin( bbMinTx, bbMinTy, bbMinTx, bbMinTy );
		var end = ConvertHoardingMapTileToWorldOrigin( bbMinTx + direction.Dx, bbMinTy + direction.Dy, bbMinTx, bbMinTy );
		var delta = end - start;

		if ( MathF.Abs( delta.X ) >= MathF.Abs( delta.Z ) )
		{
			if ( delta.X > 0f )
				return Vector3.Zero;
			if ( delta.X < 0f )
				return new Vector3( 0f, Mathf.Pi, 0f );
		}

		if ( delta.Z < 0f )
			return new Vector3( 0f, Mathf.Pi * 0.5f, 0f );
		if ( delta.Z > 0f )
			return new Vector3( 0f, -Mathf.Pi * 0.5f, 0f );

		return Vector3.Zero;
	}

	private List<HoardingArchetypeInfo> LoadHoardingArchetypes( string wadVfsPath, IEnumerable<string> meshList )
	{
		var result = new List<HoardingArchetypeInfo>();
		foreach ( var fileName in meshList )
		{
			string path = $"{wadVfsPath}/{fileName}";
			if ( !_fs.FileExists( path ) )
				continue;

			try
			{
				var model = new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
				if ( !TryMeasureHoardingArchetype( model, out var meshName, out var footprint, out float height ) )
					continue;

				result.Add( new HoardingArchetypeInfo( fileName, meshName, footprint, height ) );
			}
			catch
			{
			}
		}

		return result;
	}

	private static HoardingArchetypeInfo? SelectBestHoardingArchetype(
		IEnumerable<HoardingArchetypeInfo> candidates,
		bool preferStraight = false,
		bool preferBend = false )
	{
		HoardingArchetypeInfo? best = null;
		int bestScore = int.MinValue;
		foreach ( var candidate in candidates )
		{
			int score = 0;
			string meshName = candidate.MeshName ?? string.Empty;
			float minFootprint = Mathf.Min( candidate.Footprint.X, candidate.Footprint.Y );
			float maxFootprint = Mathf.Max( candidate.Footprint.X, candidate.Footprint.Y );

			if ( preferStraight )
			{
				if ( meshName.Contains( "straight", StringComparison.OrdinalIgnoreCase ) )
					score += 500;
				if ( meshName.Contains( "line", StringComparison.OrdinalIgnoreCase ) )
					score += 300;
				if ( minFootprint < 3f )
					score -= 600;
				score += (int)( maxFootprint * 10f );
			}
			else if ( preferBend )
			{
				if ( meshName.Contains( "bend", StringComparison.OrdinalIgnoreCase ) )
					score += 500;
				score += (int)( ( candidate.Footprint.X + candidate.Footprint.Y ) * 10f );
			}
			else
			{
				score += (int)( ( candidate.Footprint.X + candidate.Footprint.Y ) * 10f );
			}

			if ( score > bestScore )
			{
				best = candidate;
				bestScore = score;
			}
		}

		return best;
	}

	private static bool TryMeasureHoardingArchetype(
		OpenTP.ModelFile model,
		out string meshName,
		out Vector2 footprint,
		out float height )
	{
		meshName = string.Empty;
		footprint = Vector2.Zero;
		height = 0f;
		if ( model.Meshes.Count == 0 )
			return false;

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms,
			parentIndices,
			inheritParentBasis,
			meshes: model.Meshes );

		float minX = float.MaxValue;
		float minY = float.MaxValue;
		float minZ = float.MaxValue;
		float maxX = float.MinValue;
		float maxY = float.MinValue;
		float maxZ = float.MinValue;

		for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
		{
			if ( string.IsNullOrWhiteSpace( meshName ) )
				meshName = ( model.Meshes[meshIndex].Name ?? string.Empty ).TrimEnd( '\0' );

			foreach ( var vertex in model.Meshes[meshIndex].Vertices )
			{
				var local = new System.Numerics.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z );
				var position = System.Numerics.Vector3.Transform( local, worldTransforms[meshIndex] );
				minX = MathF.Min( minX, position.X );
				minY = MathF.Min( minY, position.Y );
				minZ = MathF.Min( minZ, position.Z );
				maxX = MathF.Max( maxX, position.X );
				maxY = MathF.Max( maxY, position.Y );
				maxZ = MathF.Max( maxZ, position.Z );
			}
		}

		if ( minX == float.MaxValue )
			return false;

		footprint = new Vector2( maxX - minX, maxZ - minZ );
		height = maxY - minY;
		return true;
	}

	private static Vector3 ResolveHoardingBoundsOffset( OpenTP.ModelFile model, Vector3 rotation )
	{
		if ( model.Meshes.Count == 0 )
			return Vector3.Zero;

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms,
			parentIndices,
			inheritParentBasis,
			meshes: model.Meshes );

		float minX = float.MaxValue;
		float minZ = float.MaxValue;
		float maxX = float.MinValue;
		float maxZ = float.MinValue;

		for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
		{
			foreach ( var vertex in model.Meshes[meshIndex].Vertices )
			{
				var local = new System.Numerics.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z );
				var position = System.Numerics.Vector3.Transform( local, worldTransforms[meshIndex] );
				minX = MathF.Min( minX, position.X );
				minZ = MathF.Min( minZ, position.Z );
				maxX = MathF.Max( maxX, position.X );
				maxZ = MathF.Max( maxZ, position.Z );
			}
		}

		if ( minX == float.MaxValue || minZ == float.MaxValue )
			return Vector3.Zero;

		var corners = new[]
		{
			new Vector3( minX, 0f, minZ ),
			new Vector3( minX, 0f, maxZ ),
			new Vector3( maxX, 0f, minZ ),
			new Vector3( maxX, 0f, maxZ ),
		};
		var basis = Basis.FromEuler( rotation );
		float rotatedMinX = float.MaxValue;
		float rotatedMinZ = float.MaxValue;
		foreach ( var corner in corners )
		{
			var rotated = basis * corner;
			rotatedMinX = Mathf.Min( rotatedMinX, rotated.X );
			rotatedMinZ = Mathf.Min( rotatedMinZ, rotated.Z );
		}

		return new Vector3( -rotatedMinX, 0f, -rotatedMinZ );
	}

	private void LoadObstacles( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "obstacle",
				VisibilityPredicate: o => o?.IsObstacle == true || o?.IsCameraPath == true ) );

	private void LoadFeatures( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "feature",
				VisibilityPredicate: o => o?.WhichUiType == 4 && o?.Name != "End" ) );

	private void LoadRides( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "ride",
				SpecialOnly: true,
				UseRseControl: false ) );

	private void LoadShops( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "shop",
				SpecialOnly: true,
				UseRseControl: true ) );

	private void InstallCategory( LevelCategoryInstallRequest request )
	{
		_categoryInstaller.Install( request );
	}

	private OpenTP.RseFile? TryLoadRseFile( string rsePath, string wadName )
	{
		if ( string.IsNullOrEmpty( rsePath ) || !_fs.FileExists( rsePath ) )
			return null;

		try
		{
			return new OpenTP.RseFile( new System.IO.MemoryStream( _fs.ReadAllBytes( rsePath ) ) );
		}
		catch ( Exception ex )
		{
			GD.Print( $"[LevelLoader] RSE parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private OpenTP.HmpFile? TryLoadHmpFile( string hmpPath, string wadName )
	{
		if ( string.IsNullOrEmpty( hmpPath ) || !_fs.FileExists( hmpPath ) )
			return null;

		try
		{
			return new OpenTP.HmpFile( new System.IO.MemoryStream( _fs.ReadAllBytes( hmpPath ) ) );
		}
		catch ( Exception ex )
		{
			GD.Print( $"[LevelLoader] HMP parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private string ResolveCaseInsensitiveCompanionPath( string vfsDirectory, string fileName )
	{
		var directPath = $"{vfsDirectory}/{fileName}";
		if ( _fs.FileExists( directPath ) )
			return directPath;

		var absDirectory = _fs.GetAbsolutePath( vfsDirectory );
		if ( !System.IO.Directory.Exists( absDirectory ) )
			return directPath;

		var match = System.IO.Directory
			.EnumerateFiles( absDirectory )
			.FirstOrDefault( path =>
				string.Equals( System.IO.Path.GetFileName( path ), fileName, StringComparison.OrdinalIgnoreCase ) );
		if ( match == null )
			return directPath;

		return _fs.GetRelativePath( match ).TrimStart( '/' );
	}
}
