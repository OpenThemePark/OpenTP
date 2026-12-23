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
	private readonly record struct HoardingPlacementInfo(
		HoardingStepAnchor Anchor,
		HoardingDirection Direction,
		string Kind,
		int SequenceIndex,
		string FileName );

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
		var endArchetypes = SelectHoardingArchetypes(
			archetypes.Where( item => item.FileName.Contains( "end", StringComparison.OrdinalIgnoreCase ) ) );
		var bendArchetypes = SelectHoardingArchetypes(
			archetypes.Where( item => item.FileName.Contains( "fob", StringComparison.OrdinalIgnoreCase ) ),
			preferBend: true );
		var straightArchetypes = SelectHoardingArchetypes(
			archetypes.Where( item => item.FileName.Contains( "fos", StringComparison.OrdinalIgnoreCase ) ),
			preferStraight: true );
		if ( endArchetypes.Length == 0 || bendArchetypes.Length == 0 || straightArchetypes.Length == 0 )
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

		var placements = BuildHoardingPlacements( anchors, endArchetypes, bendArchetypes, straightArchetypes );
		if ( placements.Count == 0 )
			return false;

		int spawnedCount = 0;
		foreach ( var placement in placements )
		{
			string path = $"{wadVfsPath}/{placement.FileName}";
			if ( !_fs.FileExists( path ) )
				continue;

			try
			{
				var model = new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
				if ( !SpawnModel( model, placement.FileName, texCache, parent, out var spawned ) || spawned == null )
					continue;

				var rotation = ResolveHoardingHeading( placement.Direction, bbMinTx, bbMinTy );
				var boundsOffset = ResolveHoardingBoundsOffset( model, rotation );
				var worldOrigin = ConvertHoardingMapTileToWorldOrigin( placement.Anchor.MapX, placement.Anchor.MapY, bbMinTx, bbMinTy );
				var finalPosition = worldOrigin + boundsOffset;
				finalPosition = SnapHoardingPositionToTerrain( finalPosition );

				spawned.Instance.Rotation = rotation;
				spawned.Instance.Position = finalPosition;
				spawned.Instance.SetMeta( "dbg_hoarding_anchor", $"{placement.Anchor.MapX},{placement.Anchor.MapY}" );
				spawned.Instance.SetMeta( "dbg_hoarding_kind", placement.Kind );
				spawned.Instance.SetMeta( "dbg_hoarding_sequence", placement.SequenceIndex );
				spawned.Instance.SetMeta( "dbg_hoarding_variant", placement.FileName );
				_terrainModels.Add( spawned );
				spawnedCount++;
			}
			catch ( Exception ex )
			{
				GD.Print( $"[LevelLoader] hoardings/{Path.GetFileNameWithoutExtension( placement.FileName )}: layout spawn skipped: {ex.Message}" );
			}
		}

		if ( spawnedCount <= 0 )
			return false;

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
			for ( int step = 0; step <= length; step++ )
			{
				AddHoardingAnchorIfUnique( anchors, new HoardingStepAnchor(
					current.X + dx * step,
					current.Y + dy * step ) );
			}
		}

		return anchors;
	}

	private static void AddHoardingAnchorIfUnique( List<HoardingStepAnchor> anchors, HoardingStepAnchor anchor )
	{
		if ( anchors.Count != 0 && anchors[^1].Equals( anchor ) )
			return;

		anchors.Add( anchor );
	}

	private static HoardingDirection GetDirectionBetween( HoardingStepAnchor from, HoardingStepAnchor to )
		=> new( Math.Sign( to.MapX - from.MapX ), Math.Sign( to.MapY - from.MapY ) );

	private static bool SameDirection( HoardingDirection a, HoardingDirection b )
		=> a.Dx == b.Dx && a.Dy == b.Dy;

	private static List<HoardingPlacementInfo> BuildHoardingPlacements(
		IReadOnlyList<HoardingStepAnchor> anchors,
		IReadOnlyList<HoardingArchetypeInfo> endArchetypes,
		IReadOnlyList<HoardingArchetypeInfo> bendArchetypes,
		IReadOnlyList<HoardingArchetypeInfo> straightArchetypes )
	{
		var placements = new List<HoardingPlacementInfo>( anchors.Count );
		if ( anchors.Count == 0 )
			return placements;

		for ( int anchorIndex = 0; anchorIndex < anchors.Count; anchorIndex++ )
		{
			bool isFirst = anchorIndex == 0;
			bool isLast = anchorIndex == anchors.Count - 1;
			var incoming = anchorIndex > 0 ? GetDirectionBetween( anchors[anchorIndex - 1], anchors[anchorIndex] ) : default;
			var outgoing = anchorIndex < anchors.Count - 1 ? GetDirectionBetween( anchors[anchorIndex], anchors[anchorIndex + 1] ) : default;
			bool isCorner = !isFirst && !isLast && !SameDirection( incoming, outgoing );
			var direction = isLast && !isCorner ? incoming : outgoing;
			if ( direction.Dx == 0 && direction.Dy == 0 )
				direction = anchorIndex > 0 ? incoming : new HoardingDirection( 1, 0 );

			string kind;
			string fileName;
			if ( isFirst || isLast )
			{
				kind = "end";
				fileName = SelectOrderedHoardingVariant( endArchetypes, anchorIndex );
			}
			else if ( isCorner )
			{
				kind = "corner";
				fileName = SelectOrderedHoardingVariant( bendArchetypes, anchorIndex );
			}
			else
			{
				kind = "straight";
				fileName = SelectOrderedHoardingVariant( straightArchetypes, anchorIndex );
			}

			placements.Add( new HoardingPlacementInfo(
				anchors[anchorIndex],
				direction,
				kind,
				anchorIndex,
				fileName ) );
		}

		return placements;
	}

	private static string SelectOrderedHoardingVariant( IReadOnlyList<HoardingArchetypeInfo> archetypes, int sequenceIndex )
	{
		if ( archetypes.Count == 0 )
			return string.Empty;

		return archetypes[Math.Abs( sequenceIndex ) % archetypes.Count].FileName;
	}

	private static Vector3 ResolveHoardingHeading( HoardingDirection direction, int bbMinTx, int bbMinTy )
	{
		var start = ConvertHoardingMapTileToWorldOrigin( bbMinTx, bbMinTy, bbMinTx, bbMinTy );
		var end = ConvertHoardingMapTileToWorldOrigin( bbMinTx + direction.Dx, bbMinTy + direction.Dy, bbMinTx, bbMinTy );
		var delta = end - start;

		if ( MathF.Abs( delta.X ) >= MathF.Abs( delta.Z ) )
		{
			if ( delta.X > 0f )
				return new Vector3( 0f, -Mathf.Pi * 0.5f, 0f );
			if ( delta.X < 0f )
				return new Vector3( 0f, Mathf.Pi * 0.5f, 0f );
		}

		if ( delta.Z < 0f )
			return Vector3.Zero;
		if ( delta.Z > 0f )
			return new Vector3( 0f, Mathf.Pi, 0f );

		return Vector3.Zero;
	}

	private Vector3 SnapHoardingPositionToTerrain( Vector3 position )
	{
		if ( !TryGetTerrainHeightAtWorldXZ( position.X, position.Z, out float terrainY ) )
			return position;

		return new Vector3( position.X, terrainY, position.Z );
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

	private static HoardingArchetypeInfo[] SelectHoardingArchetypes(
		IEnumerable<HoardingArchetypeInfo> candidates,
		bool preferStraight = false,
		bool preferBend = false )
	{
		return candidates
			.Select( candidate => new
			{
				Candidate = candidate,
				Score = ScoreHoardingArchetype( candidate, preferStraight, preferBend ),
			} )
			.OrderByDescending( item => item.Score )
			.ThenBy( item => item.Candidate.FileName, StringComparer.OrdinalIgnoreCase )
			.Select( item => item.Candidate )
			.ToArray();
	}

	private static int ScoreHoardingArchetype(
		HoardingArchetypeInfo candidate,
		bool preferStraight,
		bool preferBend )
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

		return score;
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

	private void LoadFeatures( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent, TpiLevelInfo level )
	{
		var installed = _categoryInstaller.Install(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "feature",
				VisibilityPredicate: o => o?.WhichUiType == 4 && o?.Name != "End" ) );

		if ( TransportAnimationTest )
			foreach ( var item in installed )
				if ( item.WadName.ToLowerInvariant() is "bus" or "heli" or "mono" or "seaplane" or "ferry" )
					item.RootNode.GetNodeOrNull<GodotRideVM>( $"{item.WadName}_rse" )
						?.AddChild( new TransportAnimationLoop { Name = "TransportTestLoop" } );

		// Crossing geometry is authored relative to the park's fixed-item origin.
		// Other world-space scenery can already contain absolute coordinates.
		var origin = ((ILevelLoadInstallerHost)this).EngineOffsetsToLocalOrigin(
			level.FixedItemOriginX, level.FixedItemOriginY );
		if ( origin == Vector3.Zero )
			return;
		foreach ( var item in installed )
		{
			if ( item.ObjectInfo is not { DontApplyOffset: true, HasEngineMapOffsetOverride: false, MapOffsetX: 0, MapOffsetY: 0 } )
				continue;
			var vm = item.RootNode.GetNodeOrNull<GodotRideVM>( $"{item.WadName}_rse" );
			if ( vm?.HasVar( "VAR_CROSSINGSTAT" ) == true )
				item.RootNode.Position = origin;
		}
	}

	private void LoadRides( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "ride",
				SpecialOnly: true ) );

	private void LoadShops( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "shop",
				SpecialOnly: true ) );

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
