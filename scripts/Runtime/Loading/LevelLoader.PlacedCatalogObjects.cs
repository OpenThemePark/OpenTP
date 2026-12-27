using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

public partial class LevelLoader
{
	private const float PlacedObjectLiftY = 0.08f;
	private readonly Dictionary<string, Node3D> _placementTemplateByObjectId = new( System.StringComparer.OrdinalIgnoreCase );
	private Node3D? _placementTemplateRoot;

	public Node3D? SpawnPlacedCatalogObject( IGameObject definition, Vector2I tileCoord )
	{
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) || definition.Metadata == null )
			return null;

		var footprint = PlacementValidator.GetPlacedShapeCells( definition.Metadata, tileCoord.X, tileCoord.Y );
		var placementAnchor = ResolvePlacementAnchor( footprint, tileCoord );
		if ( !_terrainModule.TryGetTerrainTileWorldCenter( placementAnchor.AnchorTile.X, placementAnchor.AnchorTile.Y, out var tileCenter ) )
			return null;

		var parent = EnsurePlacedObjectParent( definition.SubDir );
		var spawnTimer = Stopwatch.StartNew();
		var root = InstantiatePlacementTemplate( definition, out int animationsBefore );
		if ( root == null )
			return null;

		int animationsAfter = _compactTerrainAnimations.Count;
		root.Name = $"{definition.WadName}_{tileCoord.X}_{tileCoord.Y}";
		root.SetMeta( "dbg_catalog_id", definition.Id );
		root.SetMeta( "dbg_catalog_subdir", definition.SubDir );
		root.SetMeta( "dbg_catalog_wad", definition.WadName );
		parent.AddChild( root );

		int turns = definition.Metadata.PlacementTurns;
		float yaw = turns * Mathf.Pi / 2;
		root.Rotate( Vector3.Up, yaw );
		var placementPosition = ResolvePlacedObjectWorldPosition( footprint, tileCenter, placementAnchor );
		placementPosition = AlignModelOrigin( root, placementPosition, footprint, turns );
		root.GlobalPosition = placementPosition;
		// Read the finished pose, before the construction clips move it.
		if ( !IsWorldPark || definition.Metadata.Addon?.UpgradeType != 1 )
		{
			var opened = OpenFloorUnder( root, footprint );
			ConformBaseToTerrain( root, footprint, opened );
		}
		BindObjectInteractionRecursive( root );
		AttachPlacedObjectAnimationControllers( definition, root, animationsBefore, animationsAfter );
		TriggerConstructAnimationsUnder( root );
		spawnTimer.Stop();
		GD.Print( $"[LevelLoader] placement/{definition.Id}: instanced in {spawnTimer.ElapsedMilliseconds} ms" );

		return root;
	}

	public Node3D? PlaceCatalogObjectAtTileById( string objectId, int tileX, int tileY )
	{
		var definition = _objectCatalog.Get( objectId );
		if ( definition?.Metadata is not { IsPhotoBooth: false } || !_terrainModule.CanPlaceObject( definition.Metadata, tileX, tileY ) )
			return null;

		return PlaceCatalogueBuilding( definition, new Vector2I( tileX, tileY ) );
	}

	// Keep the selected rotation, including on a second instance of the same ride.
	private Node3D? PlaceCatalogueBuilding( IGameObject definition, Vector2I anchor )
	{
		var (tileX, tileY) = (anchor.X, anchor.Y);
		var root = SpawnPlacedCatalogObject( definition, anchor );
		if ( root == null )
			return null;

		if ( !_terrainModule.PlaceObjectFootprint( definition.Metadata!, tileX, tileY ) )
		{
			root.QueueFree();
			return null;
		}

		_terrainModule.RegisterPlacedObject( root, definition.Metadata!, tileX, tileY );
		return root;
	}

	public Node3D? PlaceCatalogObjectAtScreenPosition( string objectId, float screenX, float screenY )
	{
		if ( string.IsNullOrWhiteSpace( objectId ) || _interactionCamera == null ||
			!_terrainModule.TryProjectMouseToTerrainTileWorld( _interactionCamera, new Vector2( screenX, screenY ), out var tile, out _ ) )
			return null;

		return PlaceCatalogObjectAtTileById( objectId, tile.X, tile.Y );
	}

	private void AttachPlacedObjectAnimationControllers(
		IGameObject definition,
		Node3D root,
		int animationsBefore,
		int animationsAfter )
	{
		if ( _fs == null )
			return;

		string vfsBase = ResolveCategoryDir( definition.SubDir );
		string companionDir = $"{vfsBase}/{definition.WadName}";
		bool hasRse = _fs.FileExists( ResolveCaseInsensitiveCompanionPath( companionDir, $"{definition.WadName}.RSE" ) );
		bool hasHmp = _fs.FileExists( ResolveCaseInsensitiveCompanionPath( companionDir, $"{definition.WadName}.hmp" ) );
		if ( !hasRse && !hasHmp )
			return;

		var installedWad = new InstalledLevelWad(
			RootNode: root,
			WadName: definition.WadName,
			Label: definition.Category == ObjectCategory.Feature ? "feature" : definition.Category == ObjectCategory.Sideshow ? "sideshow" : "placed",
			ObjectInfo: definition.Metadata,
			VfsBase: vfsBase,
			WadVfsPath: definition.WadPath,
			HasRse: hasRse,
			HasHmp: hasHmp,
			AnimationsBefore: animationsBefore,
			AnimationsAfter: animationsAfter,
			ControllerDriven: true );
		new LevelRuntimeAttachmentInstaller( this ).AttachControllers( installedWad );
	}

	private readonly record struct PlacementAnchor( Vector2I AnchorTile, Vector2 LocalOffset );

	private Vector3 ResolvePlacedObjectWorldPosition(
		IReadOnlyList<PlacementValidator.PlacedShapeCell> footprint,
		Vector3 tileCenter,
		PlacementAnchor placementAnchor )
	{
		var position = new Vector3(
			tileCenter.X + placementAnchor.LocalOffset.X,
			tileCenter.Y,
			tileCenter.Z + placementAnchor.LocalOffset.Y );

		position.Y = FootprintHeight( footprint, position ) + PlacedObjectLiftY;
		return position;
	}

	// Game.exe 004C9B60: halfway between the lowest and highest corner under the object.
	private float FootprintHeight( IReadOnlyList<PlacementValidator.PlacedShapeCell> footprint, Vector3 fallback )
	{
		float lowest = float.MaxValue, highest = float.MinValue;
		foreach ( var cell in footprint )
		{
			var origin = OpenTP.Simulation.World.ParkMapTransform.TileOrigin( cell.TileX, cell.TileY, _bbMinTx, _bbMinTy, TileGrid.TileWorldSize );
			for ( int corner = 0; corner < 4; corner++ )
			{
				var world = ToGlobal( new Vector3( origin.X + (corner & 1) * TileGrid.TileWorldSize, 0, origin.Z - (corner >> 1) * TileGrid.TileWorldSize ) );
				if ( !TryGetTerrainHeightAtWorldXZ( world.X, world.Z, out float height ) ) continue;
				lowest = Mathf.Min( lowest, height );
				highest = Mathf.Max( highest, height );
			}
		}
		if ( lowest <= highest ) return (lowest + highest) * 0.5f;
		return TryGetTerrainHeightAtWorldXZ( fallback.X, fallback.Z, out float ground ) ? ground : fallback.Y;
	}

	private static PlacementAnchor ResolvePlacementAnchor(
		IReadOnlyList<PlacementValidator.PlacedShapeCell> footprint,
		Vector2I fallbackTile )
	{
		if ( footprint.Count == 0 )
			return new PlacementAnchor( fallbackTile, Vector2.Zero );

		int minX = int.MaxValue;
		int maxX = int.MinValue;
		int minY = int.MaxValue;
		int maxY = int.MinValue;
		foreach ( var cell in footprint )
		{
			minX = Mathf.Min( minX, cell.TileX );
			maxX = Mathf.Max( maxX, cell.TileX );
			minY = Mathf.Min( minY, cell.TileY );
			maxY = Mathf.Max( maxY, cell.TileY );
		}

		var anchorTile = new Vector2I( minX, minY );
		float offsetX = ( maxY - minY ) * TileGrid.TileWorldSize * 0.5f;
		float offsetZ = -( maxX - minX ) * TileGrid.TileWorldSize * 0.5f;
		return new PlacementAnchor( anchorTile, new Vector2( offsetX, offsetZ ) );
	}

	private void WarmPlacementTemplateCache( LoadingScreen loading )
	{
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) )
			return;

		EnsurePlacementTemplateRoot();
		var terrainTextures = GetOrBuildTerrainTextureCache();

		int warmed = 0;
		int index = 0;
		foreach ( var definition in _objectCatalog.GetAll() )
		{
			loading.Draw( 78 + 18 * index++ / _objectCatalog.Count );
			if ( definition.Metadata == null || _placementTemplateByObjectId.ContainsKey( definition.Id ) )
				continue;

			if ( BuildPlacementTemplate( definition, terrainTextures ) != null )
				warmed++;
		}

		GD.Print( $"[LevelLoader] Warmed {warmed} placement template(s) for '{CurrentLevel}'" );
	}

	private void ClearPlacementTemplateCache()
	{
		_placementTemplateByObjectId.Clear();
		if ( _placementTemplateRoot != null && GodotObject.IsInstanceValid( _placementTemplateRoot ) )
			_placementTemplateRoot.QueueFree();
		_placementTemplateRoot = null;
	}

	private Node3D EnsurePlacementTemplateRoot()
	{
		if ( _placementTemplateRoot != null && GodotObject.IsInstanceValid( _placementTemplateRoot ) )
			return _placementTemplateRoot;

		_placementTemplateRoot = new Node3D
		{
			Name = "_placement_templates",
			Visible = false,
			ProcessMode = ProcessModeEnum.Disabled,
		};
		AddChild( _placementTemplateRoot );
		return _placementTemplateRoot;
	}

	private Node3D? InstantiatePlacementTemplate( IGameObject definition, out int animationsBefore )
	{
		animationsBefore = 0;
		if ( !_placementTemplateByObjectId.TryGetValue( definition.Id, out var template ) ||
		     !GodotObject.IsInstanceValid( template ) )
		{
			template = BuildPlacementTemplate( definition, GetOrBuildTerrainTextureCache() );
			if ( template == null )
				return null;
		}

		// Counted only now: a template built on first use registers clips of its own,
		// and the placed object's script must not drive those hidden ones.
		animationsBefore = _compactTerrainAnimations.Count;
		var clone = InstantiateTemplateClone( template, cloneAnimations: true );
		if (clone != null) ApplyCatalogSign(clone, definition);
		return clone;
	}

	private Node3D? BuildPlacementTemplate( IGameObject definition, Dictionary<string, ImageTexture> terrainTextures )
	{
		var templateRoot = EnsurePlacementTemplateRoot();
		var root = CreatePlacementRoot( definition, terrainTextures, ProcessModeEnum.Disabled );
		if ( root == null )
			return null;

		templateRoot.AddChild( root );
		_placementTemplateByObjectId[definition.Id] = root;
		return root;
	}

	private Node3D? CreatePlacementRoot( IGameObject definition, Dictionary<string, ImageTexture> terrainTextures, ProcessModeEnum processMode )
	{
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) || definition.Metadata == null )
			return null;

		var root = new Node3D
		{
			Name = $"{definition.WadName}_template",
			ProcessMode = processMode,
		};
		root.SetMeta( "dbg_catalog_id", definition.Id );
		root.SetMeta( "dbg_catalog_subdir", definition.SubDir );
		root.SetMeta( "dbg_catalog_wad", definition.WadName );
		root.SetMeta( "dbg_uses_catalog_clips", UsesCatalogClips( definition ) );

		string companionDir = $"{ResolveCategoryDir( definition.SubDir )}/{definition.WadName}";
		bool controllerDriven = _fs.FileExists( ResolveCaseInsensitiveCompanionPath( companionDir, $"{definition.WadName}.RSE" ) ) ||
			_fs.FileExists( ResolveCaseInsensitiveCompanionPath( companionDir, $"{definition.WadName}.hmp" ) );
		var wadOwnTex = GetOrLoadWadTextureCache( definition.WadPath );
		var wadTexNames = new HashSet<string>( wadOwnTex.Keys, System.StringComparer.OrdinalIgnoreCase );
		var localTex = new Dictionary<string, ImageTexture>( terrainTextures, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in wadOwnTex )
			localTex[kv.Key] = kv.Value;

		LoadWadMeshes(
			definition.WadPath,
			localTex,
			root,
			$"placed_template/{definition.Id}",
			rseControlled: controllerDriven,
			autoPlayCompactAnimations: false,
			texAnimEnabled: true,
			wadTexNames: wadTexNames,
			supplementalMeshNames: definition.Metadata.SupplementalMeshes,
			skipRideTemplateMeshes: IsWorldKart( definition.Metadata ),
			runtimeWadStem: definition.WadName );
		ApplyCatalogObjectSceneRotation( root, definition.Metadata, definition.WadPath, "placed_template", definition.WadName );
		RememberModelOrigin( root, definition );

		if ( !IsWorldPark || definition.Metadata.Addon?.UpgradeType != 1 )
			root.AddChild( new ObjectInteractor() );

		return root;
	}

	private const string CornerOriginMeta = "dbg_model_origin_on_corner";

	// Models are authored from a footprint corner. The loader moves some of them
	// to their centre; the others still have their origin on that corner.
	private void RememberModelOrigin( Node3D root, IGameObject definition )
	{
		var path = $"{definition.WadPath}/{definition.WadName}.md2";
		if ( !_fs.FileExists( path ) )
			return;
		var model = new OpenTP.ModelFile( new System.IO.MemoryStream( _fs.ReadAllBytes( path ) ) );
		var recentring = OpenTP.ModelTransformComposer.FootprintRecentering( model.Meshes );
		root.SetMeta( CornerOriginMeta, recentring == System.Numerics.Vector3.Zero );
	}

	// Game.exe puts the origin on the grid corner of the footprint (004C9ED0). From the
	// footprint centre that corner turns with the object.
	private static Vector3 AlignModelOrigin( Node3D root, Vector3 centre,
		IReadOnlyList<PlacementValidator.PlacedShapeCell> footprint, int turns )
	{
		if ( !root.HasMeta( CornerOriginMeta ) || !root.GetMeta( CornerOriginMeta ).AsBool() )
			return centre;
		int rows = footprint.Max( cell => cell.TileX ) - footprint.Min( cell => cell.TileX ) + 1;
		int columns = footprint.Max( cell => cell.TileY ) - footprint.Min( cell => cell.TileY ) + 1;
		if ( turns % 2 != 0 ) (rows, columns) = (columns, rows);
		var corner = new Vector3( -columns, 0, rows ) * (TileGrid.TileWorldSize * 0.5f);
		return centre + corner.Rotated( Vector3.Up, turns * Mathf.Pi / 2 );
	}

	private void TriggerConstructAnimationsUnder( Node3D root )
	{
		if ( !EnableAnimations || _placingBuilt )
			return;

		int triggered = 0;
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( !GodotObject.IsInstanceValid( anim.Instance ) )
				continue;
			if ( !IsConstructCompactAnimationFile( anim.AnimationFileName ) )
				continue;
			if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
				continue;

			anim.LastSeekFraction = -1f;
			anim.ElapsedMs = 0;
			anim.RebuildElapsedMs = 0;
			anim.CurrentFrame = 0;
			anim.HasCompleted = false;
			anim.IsPlaying = true;
			anim.ShouldLoop = false;
			SeekAnimationInternal( anim, 0f );
			anim.MetadataNode.SetMeta( "dbg_anim_current_frame", 0 );
			triggered++;
		}

		foreach ( var anim in _unknownConstructAnimations )
		{
			if ( !GodotObject.IsInstanceValid( anim.Instance ) )
				continue;
			if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
				continue;

			anim.LastSeekFraction = -1f;
			anim.ElapsedMs = 0;
			anim.CurrentFrame = 0;
			anim.HasCompleted = false;
			anim.IsPlaying = true;
			anim.ShouldLoop = false;
			anim.DebugAdvanceLogCount = 0;
			SeekUnknownConstructAnimation( anim, 0f );
			anim.MetadataNode.SetMeta( "dbg_anim_current_frame", 0 );
			GD.Print(
				$"[LevelLoader] placement: started construct fallback '{anim.AnimationFileName}' " +
				$"for '{root.Name}' instance='{anim.Instance.Name}' totalTicks={anim.TotalTimingTicks} " +
				$"frameCount={anim.FrameCount} frameMs={anim.FrameDurationMs}" );
			triggered++;
		}

		if ( triggered > 0 )
			GD.Print( $"[LevelLoader] placement: started {triggered} construct animation(s) under '{root.Name}'" );
		else
			GD.Print( $"[LevelLoader] placement: found 0 construct animations under '{root.Name}'" );
	}

	private static bool ContainsAnimationMetadata( Node root )
	{
		if ( root.HasMeta( "dbg_anim_file" ) )
			return true;

		foreach ( Node child in root.GetChildren() )
		{
			if ( ContainsAnimationMetadata( child ) )
				return true;
		}

		return false;
	}

	private static bool IsDescendantOf( Node node, Node ancestor )
	{
		var current = node.GetParent();
		while ( current != null )
		{
			if ( current == ancestor )
				return true;
			current = current.GetParent();
		}

		return false;
	}

	private Node3D EnsurePlacedObjectParent( string subDir )
	{
		var placedRoot = GetNodeOrNull<Node3D>( "placed_objects" ) ?? AddNamedChild( "placed_objects" );
		var subDirNode = placedRoot.GetNodeOrNull<Node3D>( subDir );
		if ( subDirNode != null )
			return subDirNode;

		subDirNode = new Node3D { Name = subDir };
		placedRoot.AddChild( subDirNode );
		return subDirNode;
	}

	private void ApplyCatalogObjectSceneRotation(
		Node3D node,
		TpiObjectInfo? obj,
		string wadVfsPath,
		string label,
		string wadName )
	{
		if ( _fs == null || obj?.DontApplyOffset != true )
			return;

		if ( !TryResolveWorldSpaceSceneRotation( _fs, wadVfsPath, out var rotationDegrees ) )
			return;

		node.RotationDegrees = rotationDegrees;
		GD.Print( $"[LevelLoader] {label}/{wadName}: applied catalog scene rotation {rotationDegrees}" );
	}

	private static bool TryResolveWorldSpaceSceneRotation(
		OpenTP.BaseFileSystem fs,
		string wadVfsPath,
		out Vector3 rotationDegrees )
	{
		rotationDegrees = Vector3.Zero;
		var qickloadPath = $"{wadVfsPath}/qickload.txt";
		if ( !fs.FileExists( qickloadPath ) )
			return false;

		var meshList = fs.ReadAllText( qickloadPath )
			.Split( '\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries );

		foreach ( var entry in meshList )
		{
			if ( !entry.EndsWith( ".MD2", System.StringComparison.OrdinalIgnoreCase ) ||
			     entry.EndsWith( "newenv.MD2", System.StringComparison.OrdinalIgnoreCase ) )
				continue;

			var modelPath = $"{wadVfsPath}/{entry}";
			if ( !fs.FileExists( modelPath ) )
				continue;

			try
			{
				using var stream = new System.IO.MemoryStream( fs.ReadAllBytes( modelPath ) );
				var model = new OpenTP.ModelFile( stream );
				if ( model.Meshes.Count == 0 )
					continue;
				if ( TryResolveWorldSpaceSceneRotation( model.Meshes, out rotationDegrees ) )
					return true;
			}
			catch
			{
			}
		}

		return false;
	}

	private static bool TryResolveWorldSpaceSceneRotation(
		IReadOnlyList<OpenTP.ModelFile.Mesh> meshes,
		out Vector3 rotationDegrees )
	{
		rotationDegrees = Vector3.Zero;
		if ( meshes.Count == 0 )
			return false;

		int rootIndex = FindSceneRootMeshIndex( meshes );
		if ( rootIndex < 0 || rootIndex >= meshes.Count )
			return false;

		var normalizedLocalTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( meshes );
		if ( rootIndex >= normalizedLocalTransforms.Length )
			return false;

		var transform = normalizedLocalTransforms[rootIndex];
		var up = new System.Numerics.Vector3( transform.M21, transform.M22, transform.M23 );
		if ( up.LengthSquared() <= 0.0001f )
			return false;

		up = System.Numerics.Vector3.Normalize( up );
		float absX = System.MathF.Abs( up.X );
		float absY = System.MathF.Abs( up.Y );
		float absZ = System.MathF.Abs( up.Z );

		if ( absY >= absX && absY >= absZ )
			return false;

		if ( absZ >= absX )
		{
			rotationDegrees = new Vector3( up.Z > 0f ? -90f : 90f, 0f, 0f );
			return true;
		}

		rotationDegrees = new Vector3( 0f, 0f, up.X > 0f ? 90f : -90f );
		return true;
	}

	private static int FindSceneRootMeshIndex( IReadOnlyList<OpenTP.ModelFile.Mesh> meshes )
	{
		int bestIndex = -1;
		int bestDescendants = -1;
		int bestVertices = -1;

		for ( int meshIndex = 0; meshIndex < meshes.Count; meshIndex++ )
		{
			var mesh = meshes[meshIndex];
			if ( mesh.ParentIndex >= 0 || mesh.Vertices == null || mesh.Vertices.Length == 0 )
				continue;

			int descendants = CountDescendants( meshes, meshIndex );
			int vertices = mesh.Vertices.Length;
			if ( descendants > bestDescendants || (descendants == bestDescendants && vertices > bestVertices) )
			{
				bestIndex = meshIndex;
				bestDescendants = descendants;
				bestVertices = vertices;
			}
		}

		return bestIndex;
	}

	private static int CountDescendants( IReadOnlyList<OpenTP.ModelFile.Mesh> meshes, int meshIndex )
	{
		int count = 0;
		for ( int i = 0; i < meshes.Count; i++ )
		{
			int parentIndex = meshes[i].ParentIndex;
			while ( parentIndex >= 0 )
			{
				if ( parentIndex == meshIndex )
				{
					count++;
					break;
				}

				parentIndex = parentIndex < meshes.Count ? meshes[parentIndex].ParentIndex : -1;
			}
		}

		return count;
	}
}
