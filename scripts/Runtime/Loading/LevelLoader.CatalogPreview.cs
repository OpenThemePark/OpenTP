using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

public partial class LevelLoader
{
	private readonly Dictionary<string, OpenTP.RseFile> _previewScripts = new( System.StringComparer.OrdinalIgnoreCase );
	private ShaderMaterial? _previewGroundMaterial;
	private const string PreviewBoundsPosMeta = "catalog_preview_bounds_pos";
	private const string PreviewBoundsSizeMeta = "catalog_preview_bounds_size";

	public Node3D BuildCatalogPreviewNode( string subDir, string wadName )
		=> CreateCatalogPreview( subDir, wadName, includeGround: true );

	internal Node3D CreateCatalogPreview( string subDir, string wadName, bool includeGround )
	{
		var timer = Stopwatch.StartNew();
		var definition = ResolveCatalogDefinition( subDir, wadName );
		var previewNode = definition != null
			? InstantiateCatalogPreviewTemplate( definition ) ?? new Node3D { Name = $"{wadName}_preview_missing" }
			: new Node3D { Name = $"{wadName}_preview_missing" };
		if ( includeGround && _previewGroundMaterial != null && TryGetCachedPreviewBounds( previewNode, out var bounds ) )
			AddPreviewGround( previewNode, bounds, _previewGroundMaterial );
		timer.Stop();
		GD.Print( $"[LevelLoader] catalog/{subDir}/{wadName}: preview instanced in {timer.ElapsedMilliseconds} ms" );
		return previewNode;
	}

	// Attach only to the displayed clone, after measuring the model. The extra
	// ground must not affect camera framing, placement or animation bindings.
	private static void AddPreviewGround( Node3D root, Aabb bounds, ShaderMaterial material )
	{
		float tile = TileGrid.TileWorldSize;
		float u = Mathf.Ceil( bounds.Size.X / tile - 0.001f ) + 1;
		float v = Mathf.Ceil( bounds.Size.Z / tile - 0.001f ) + 1;
		float x = u * tile / 2, z = v * tile / 2;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles, BuildSurfaceArrays(
			[new(-x, 0, -z), new(x, 0, -z), new(x, 0, z), new(-x, 0, z)],
			[new(0, v), new(u, v), new(u, 0), Vector2.Zero],
			[Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up], [0, 1, 2, 0, 2, 3] ) );
		var center = bounds.GetCenter();
		root.AddChild( new MeshInstance3D
		{
			Name = "PreviewGround", Mesh = mesh, MaterialOverride = material,
			Position = new Vector3( center.X, bounds.Position.Y + FloorTerrainClearanceY, center.Z ),
		} );
	}

	private void WarmCatalogPreviewCache( LoadingScreen loading )
	{
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) )
			return;

		EnsureCatalogPreviewTemplateRoot();
		int warmed = 0;
		int index = 0;
		foreach ( var definition in _objectCatalog.GetAll() )
		{
			loading.Draw( 55 + 23 * index++ / _objectCatalog.Count );
			if ( definition.Metadata == null || _catalogPreviewTemplateByObjectId.ContainsKey( definition.Id ) )
				continue;

			if ( BuildCatalogPreviewTemplate( definition ) != null )
				warmed++;
		}

		GD.Print( $"[LevelLoader] Warmed {warmed} catalog preview template(s) for '{CurrentLevel}'" );
	}

	private void ClearCatalogPreviewCache()
	{
		_previewScripts.Clear();
		_previewGroundMaterial = null;
		_catalogPreviewGeneration++;
		_catalogPreviewPreparations.Clear();
		_catalogPreviewTemplateByObjectId.Clear();
		if ( _catalogPreviewTemplateRoot != null && GodotObject.IsInstanceValid( _catalogPreviewTemplateRoot ) )
			_catalogPreviewTemplateRoot.QueueFree();
		_catalogPreviewTemplateRoot = null;
	}

	private Node3D EnsureCatalogPreviewTemplateRoot()
	{
		if ( _catalogPreviewTemplateRoot != null && GodotObject.IsInstanceValid( _catalogPreviewTemplateRoot ) )
			return _catalogPreviewTemplateRoot;

		_catalogPreviewTemplateRoot = new Node3D
		{
			Name = "_catalog_preview_templates",
			Visible = false,
			ProcessMode = ProcessModeEnum.Disabled,
		};
		AddChild( _catalogPreviewTemplateRoot );
		return _catalogPreviewTemplateRoot;
	}

	private Node3D? InstantiateCatalogPreviewTemplate( IGameObject definition )
	{
		PruneInvalidCatalogPreviewAnimationStates();

		if ( !_catalogPreviewTemplateByObjectId.TryGetValue( definition.Id, out var template ) ||
		     !GodotObject.IsInstanceValid( template ) )
		{
			template = BuildCatalogPreviewTemplate( definition );
			if ( template == null )
				return null;
		}

		int firstClip = _compactTerrainAnimations.Count;
		var clone = InstantiateTemplateClone( template, cloneAnimations: true );
		// Run only the displayed copy. Its private script starts at the built pose
		// and chooses the idle clips and effects without a park sound emitter.
		if ( clone != null && _previewScripts.TryGetValue( definition.Id, out var script ) )
		{
			var clips = ((ILevelLoadInstallerHost)this).GetCompactAnimationMetadataNodes(
				firstClip, _compactTerrainAnimations.Count - firstClip );
			// The VM adds sibling emitters on startup, after the parent has entered the tree.
			clone.Ready += () => clone.AddChild( new GodotRideVM
			{
				Name = "PreviewScript", IsCatalogPreview = true, RseData = script, AnimationHost = this,
				CompactAnimationResourcePath = $"{ResolveCategoryDir( definition.SubDir )}/{definition.WadName}",
				CompactAnimationNodes = clips,
			} );
		}
		if (clone != null) ApplyCatalogSign(clone, definition);
		return clone;
	}

	internal void ReleaseCatalogPreviewNode( Node3D? previewRoot )
	{
		if ( previewRoot == null || !GodotObject.IsInstanceValid( previewRoot ) )
		{
			PruneInvalidCatalogPreviewAnimationStates();
			return;
		}

		// QueueFree runs at frame end. Stop the script before unregistering its clips.
		previewRoot.ProcessMode = ProcessModeEnum.Disabled;
		_compactTerrainAnimations.RemoveAll( anim =>
			IsInvalidAnimationStateNode( anim.Instance ) ||
			IsInvalidAnimationStateNode( anim.MetadataNode ) ||
			IsSameOrDescendantOfValid( anim.Instance, previewRoot ) ||
			IsSameOrDescendantOfValid( anim.MetadataNode, previewRoot ) );
		_unknownConstructAnimations.RemoveAll( anim =>
			IsInvalidAnimationStateNode( anim.Instance ) ||
			IsInvalidAnimationStateNode( anim.MetadataNode ) ||
			IsSameOrDescendantOfValid( anim.Instance, previewRoot ) ||
			IsSameOrDescendantOfValid( anim.MetadataNode, previewRoot ) );
	}

	private void PruneInvalidCatalogPreviewAnimationStates()
	{
		_compactTerrainAnimations.RemoveAll( anim =>
			IsInvalidAnimationStateNode( anim.Instance ) ||
			IsInvalidAnimationStateNode( anim.MetadataNode ) );
		_unknownConstructAnimations.RemoveAll( anim =>
			IsInvalidAnimationStateNode( anim.Instance ) ||
			IsInvalidAnimationStateNode( anim.MetadataNode ) );
	}

	private static bool IsInvalidAnimationStateNode( Node? node )
		=> node == null || !GodotObject.IsInstanceValid( node );

	private static bool IsSameOrDescendantOfValid( Node? node, Node ancestor )
	{
		if ( IsInvalidAnimationStateNode( node ) || IsInvalidAnimationStateNode( ancestor ) )
			return false;

		var current = node;
		while ( current != null && GodotObject.IsInstanceValid( current ) )
		{
			if ( current == ancestor )
				return true;
			current = current.GetParent();
		}

		return false;
	}

	private Node3D? BuildCatalogPreviewTemplate( IGameObject definition )
	{
		var root = NewCatalogPreviewRoot( definition );
		foreach ( var _ in PopulateCatalogPreviewRoot( root, definition, parsedModels: null ) ) { }
		return StoreCatalogPreviewTemplate( definition, root );
	}

	private Node3D StoreCatalogPreviewTemplate( IGameObject definition, Node3D root )
	{
		PauseCompactAnimationsUnder( root );
		CachePreviewBounds( root );
		EnsureCatalogPreviewTemplateRoot().AddChild( root );
		_catalogPreviewTemplateByObjectId[definition.Id] = root;
		return root;
	}

	private static bool UsesCatalogClips( IGameObject definition )
		=> definition.Category is ObjectCategory.Feature or ObjectCategory.Sideshow or ObjectCategory.Facility;

	private Node3D NewCatalogPreviewRoot( IGameObject definition )
	{
		var root = new Node3D
		{
			Name = $"{definition.WadName}_preview_template",
			ProcessMode = ProcessModeEnum.Disabled,
		};
		root.SetMeta( "dbg_catalog_id", definition.Id );
		root.SetMeta( "dbg_catalog_subdir", definition.SubDir );
		root.SetMeta( "dbg_catalog_wad", definition.WadName );
		root.SetMeta( "dbg_uses_catalog_clips", UsesCatalogClips( definition ) );
		return root;
	}

	private IEnumerable<int> PopulateCatalogPreviewRoot( Node3D root, IGameObject definition,
		Dictionary<string, OpenTP.ModelFile>? parsedModels )
	{
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) || string.IsNullOrWhiteSpace( definition.WadPath ) )
			yield break;

		var wadOwnTex = GetOrLoadWadTextureCache( definition.WadPath );
		var wadTexNames = new HashSet<string>( wadOwnTex.Keys, System.StringComparer.OrdinalIgnoreCase );
		var localTex = new Dictionary<string, ImageTexture>( GetOrBuildTerrainTextureCache(), System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in wadOwnTex )
			localTex[kv.Key] = kv.Value;

		if ( definition.Category is ObjectCategory.Shop or ObjectCategory.Sideshow )
		{
			var path = ResolveCaseInsensitiveCompanionPath( definition.WadPath, $"{definition.WadName}.RSE" );
			if ( TryLoadRseFile( path, definition.WadName ) is { } script )
				_previewScripts[definition.Id] = script;
		}

		string[]? explicitMeshList = null;
		if ( string.Equals( definition.SubDir, "rides", System.StringComparison.OrdinalIgnoreCase ) )
			explicitMeshList = TryGetRidePreviewMeshList( definition.WadPath, definition.WadName );

		foreach ( var step in LoadWadMeshSteps(
			definition.WadPath,
			localTex,
			root,
			$"catalog/{definition.Id}",
			rseControlled: _previewScripts.ContainsKey( definition.Id ),
			autoPlayCompactAnimations: true,
			firstOnly: false,
			texAnimEnabled: true,
			wadTexNames: wadTexNames,
			supplementalMeshNames: definition.Metadata?.SupplementalMeshes,
			catalogMode: true,
			explicitMeshList: explicitMeshList,
			parsedModels: parsedModels ) )
			yield return step;
		ApplyCatalogObjectSceneRotation( root, definition.Metadata, definition.WadPath, $"catalog/{definition.SubDir}", definition.WadName );
	}

	private IGameObject? ResolveCatalogDefinition( string subDir, string wadName )
	{
		var id = $"{subDir}/{wadName}";
		var definition = _objectCatalog.Get( id );
		if ( definition != null )
			return definition;

		return _objectCatalog
			.GetBySubDir( subDir )
			.FirstOrDefault( obj => string.Equals( obj.WadName, wadName, System.StringComparison.OrdinalIgnoreCase ) );
	}

	private void PauseCompactAnimationsUnder( Node root )
	{
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
				continue;

			anim.IsPlaying = false;
			anim.ElapsedMs = 0;
		}
	}

	private static void CachePreviewBounds( Node3D root )
	{
		if ( !TryGetMergedMeshBounds( root, out var merged ) )
			return;

		root.SetMeta( PreviewBoundsPosMeta, merged.Position );
		root.SetMeta( PreviewBoundsSizeMeta, merged.Size );
	}

	internal static bool TryGetCachedPreviewBounds( Node3D root, out Aabb bounds )
	{
		bounds = default;
		if ( !root.HasMeta( PreviewBoundsPosMeta ) || !root.HasMeta( PreviewBoundsSizeMeta ) )
			return false;

		var position = (Vector3)root.GetMeta( PreviewBoundsPosMeta );
		var size = (Vector3)root.GetMeta( PreviewBoundsSizeMeta );
		bounds = new Aabb( position, size );
		return true;
	}

	private static bool TryGetMergedMeshBounds( Node3D root, out Aabb merged )
	{
		bool found = false;
		merged = default;
		var rootInverse = root.Transform.AffineInverse();

		foreach ( var mesh in EnumerateMeshInstances( root ) )
		{
			var localTransform = rootInverse * mesh.Transform;
			var aabb = TransformAabb( localTransform, mesh.GetAabb() );
			merged = found ? merged.Merge( aabb ) : aabb;
			found = true;
		}

		return found;
	}

	private static Aabb TransformAabb( Transform3D transform, Aabb local )
	{
		Vector3 min = local.Position;
		Vector3 max = local.End;
		var corners = new[]
		{
			transform * new Vector3( min.X, min.Y, min.Z ),
			transform * new Vector3( max.X, min.Y, min.Z ),
			transform * new Vector3( min.X, max.Y, min.Z ),
			transform * new Vector3( max.X, max.Y, min.Z ),
			transform * new Vector3( min.X, min.Y, max.Z ),
			transform * new Vector3( max.X, min.Y, max.Z ),
			transform * new Vector3( min.X, max.Y, max.Z ),
			transform * new Vector3( max.X, max.Y, max.Z ),
		};

		var worldMin = corners[0];
		var worldMax = corners[0];
		for ( int i = 1; i < corners.Length; i++ )
		{
			worldMin = worldMin.Min( corners[i] );
			worldMax = worldMax.Max( corners[i] );
		}

		return new Aabb( worldMin, worldMax - worldMin );
	}

	private static IEnumerable<MeshInstance3D> EnumerateMeshInstances( Node node )
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is MeshInstance3D mesh )
				yield return mesh;

			foreach ( var nested in EnumerateMeshInstances( child ) )
				yield return nested;
		}
	}

	private string[]? TryGetRidePreviewMeshList( string wadVfsPath, string wadName )
	{
		var qickloadPath = $"{wadVfsPath}/qickload.txt";
		if ( !_fs.FileExists( qickloadPath ) )
			return null;

		var meshList = _fs.ReadAllText( qickloadPath )
			.Split( '\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries )
			.Where( entry => entry.EndsWith( ".MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.Where( entry => !entry.EndsWith( "newenv.MD2", System.StringComparison.OrdinalIgnoreCase ) )
			.ToArray();

		if ( meshList.Length == 0 )
			return null;

		var stems = new HashSet<string>(
			meshList.Select( file => System.IO.Path.GetFileNameWithoutExtension( file ) ),
			System.StringComparer.OrdinalIgnoreCase );
		var normalizedStems = new HashSet<string>(
			stems.Select( NormalizePreviewPairStem ),
			System.StringComparer.OrdinalIgnoreCase );
		var normalizedWadName = NormalizePreviewPairStem( wadName );
		bool hasExactRidePreview = meshList.Any( file =>
			string.Equals(
				GetPreviewFamilyStem( System.IO.Path.GetFileNameWithoutExtension( file ) ),
				normalizedWadName,
				System.StringComparison.OrdinalIgnoreCase ) );

		var previewMeshList = meshList
			.Where( file => IsRidePreviewMesh(
				System.IO.Path.GetFileNameWithoutExtension( file ),
				stems,
				normalizedStems,
				normalizedWadName,
				hasExactRidePreview ) )
			.ToArray();

		if ( previewMeshList.Length == 0 )
			return null;

		return previewMeshList;
	}

	// "p" + another model of the same archive is its catalog preview, never a placed part.
	private static bool IsPairedPreview( string stem, HashSet<string> allStems, HashSet<string> normalizedStems )
	{
		if ( stem.Length < 2 || (stem[0] != 'p' && stem[0] != 'P') ) return false;
		var unprefixed = stem.Substring( 1 );
		// The preview's own idle clip, such as PJunsprayM, leaves with it.
		if ( unprefixed.EndsWith( "m", System.StringComparison.OrdinalIgnoreCase ) && allStems.Contains( unprefixed[..^1] ) )
			return true;
		return allStems.Contains( unprefixed ) || normalizedStems.Contains( NormalizePreviewPairStem( unprefixed ) );
	}

	private static bool IsRidePreviewMesh(
		string stem,
		HashSet<string> allStems,
		HashSet<string> normalizedStems,
		string normalizedWadName,
		bool hasExactRidePreview )
	{
		if ( !IsPairedPreview( stem, allStems, normalizedStems ) )
			return false;
		var familyStem = GetPreviewFamilyStem( stem );
		if ( !hasExactRidePreview )
			return true;
		if ( string.Equals( familyStem, normalizedWadName, System.StringComparison.OrdinalIgnoreCase ) )
			return true;
		return !IsNumberedRidePreviewVariant( familyStem, normalizedWadName );
	}

	private static string NormalizePreviewPairStem( string stem )
	{
		if ( string.IsNullOrWhiteSpace( stem ) )
			return string.Empty;

		var normalized = stem.ToLowerInvariant();
		for ( int suffixLength = 1; suffixLength < normalized.Length; suffixLength++ )
		{
			if ( normalized[normalized.Length - suffixLength] != 'm' )
				continue;

			bool digitsOnly = true;
			for ( int i = normalized.Length - suffixLength + 1; i < normalized.Length; i++ )
			{
				if ( !char.IsDigit( normalized[i] ) )
				{
					digitsOnly = false;
					break;
				}
			}

			if ( !digitsOnly )
				continue;

			int markerIndex = normalized.Length - suffixLength;
			if ( markerIndex > 0 && (normalized[markerIndex - 1] == '-' || normalized[markerIndex - 1] == '_') )
				return normalized.Remove( markerIndex - 1, 1 );
			break;
		}

		return normalized;
	}

	private static string GetPreviewFamilyStem( string stem )
	{
		if ( string.IsNullOrWhiteSpace( stem ) )
			return string.Empty;

		var familyStem = stem[0] == 'p' || stem[0] == 'P'
			? stem.Substring( 1 )
			: stem;
		familyStem = NormalizePreviewPairStem( familyStem );

		for ( int suffixLength = 1; suffixLength < familyStem.Length; suffixLength++ )
		{
			if ( familyStem[familyStem.Length - suffixLength] != 'm' )
				continue;

			bool digitsOnly = true;
			for ( int i = familyStem.Length - suffixLength + 1; i < familyStem.Length; i++ )
			{
				if ( !char.IsDigit( familyStem[i] ) )
				{
					digitsOnly = false;
					break;
				}
			}

			if ( digitsOnly )
				return familyStem[..(familyStem.Length - suffixLength)];
		}

		return familyStem;
	}

	private static bool IsNumberedRidePreviewVariant( string familyStem, string normalizedWadName )
	{
		if ( string.IsNullOrWhiteSpace( familyStem ) || string.IsNullOrWhiteSpace( normalizedWadName ) )
			return false;
		if ( !familyStem.StartsWith( normalizedWadName, System.StringComparison.OrdinalIgnoreCase ) )
			return false;

		var suffix = familyStem[normalizedWadName.Length..].TrimStart( '-', '_' );
		if ( suffix.Length == 0 )
			return false;

		foreach ( var ch in suffix )
		{
			if ( !char.IsDigit( ch ) )
				return false;
		}

		return true;
	}

	public string ResolveCategoryDir( string subDir )
	{
		return $"levels/{CurrentLevel}/{subDir}";
	}
}
