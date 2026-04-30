using Godot;
using System.Collections.Generic;
using System.Diagnostics;

/// <summary>
/// Loads and spawns all geometry for a TPI level.
/// Split across partial files:
///   LevelLoader.TextureCache.cs — WAD texture loading
///   LevelLoader.MeshLoader.cs  — qickload-driven model loading
///   LevelLoader.MeshSpawning.cs — MD2 mesh aggregation into Godot meshes
///   LevelLoader.MeshAnimationBinding.cs — compact / texture-swap animation helpers
///   LevelLoader.WadSubdirectoryLoader.cs — rides / features / obstacles / hoardings
///   LevelLoader.TileFloor.cs   — base.map tile grid
/// </summary>
public partial class LevelLoader : Node3D, ILevelLoadInstallerHost
{
	private readonly GameClockModule _clockModule;
	private readonly AnimationRuntimeModule _animationModule;
	private readonly ParkTerrainRuntime _terrainModule;
	private readonly LevelCategoryInstaller _categoryInstaller;
	private readonly LevelInteractionBinder _interactionBinder;
	private Camera3D? _interactionCamera;
	private Control? _interactionContextMenuParent;
	private AnimationDebugWindow? _interactionAnimationWindow;

	[Export(PropertyHint.Enum, "science,water,arabian,jungle,hallow,fantasy,space,wIntro,demo")]
	public string LevelName { get; set; } = "science";

	[Export]
	public bool EnableAnimations { get; set; } = true;

	[Export]
	public bool AnimatingTextures { get; set; } = true;

	/// <summary>
	/// Milliseconds per game tick used to convert transform-track animation timing.
	/// Transform-track files store clip duration and keyframe times in game ticks,
	/// not milliseconds.  Tune this to match the game's tick rate:
	///   33.3 ms = 30 fps  (likely for TPI)
	///   40.0 ms = 25 fps  (PAL)
	///   20.0 ms = 50 fps
	/// Morph animations (basem.MD2 style) are unaffected — their FrameDurationMs
	/// appears to already be in milliseconds.
	/// </summary>
	[Export]
	public float AnimationTickMs { get; set; } = 33.3f;

	/// <summary>
	/// Global animation playback multiplier applied across compact, construct,
	/// texture-swap, and HMP-driven animations.
	/// 1.0 = authored speed, 2.0 = twice as fast, 0.5 = half speed.
	/// </summary>
	[Export]
	public float AnimationSpeedMultiplier { get; set; } = 1.0f;

	private static readonly Shader TerrainShader =
		GD.Load<Shader>( "res://shaders/terrain.gdshader" );

	private static readonly Shader WaterSurfaceShader =
		GD.Load<Shader>( "res://shaders/terrain_water.gdshader" );

	private static readonly Shader LakeWiggleShader =
		GD.Load<Shader>( "res://shaders/lake_wiggle.gdshader" );

	private static readonly Shader PlacementPreviewSolidShader =
		GD.Load<Shader>( "res://shaders/placement_preview.gdshader" );

	private OpenTP.BaseFileSystem _fs = null!;

	// Global fonts loaded at startup
	private bool _globalFontsLoaded = false;
	private bool _lastAnimatingTextures = true;

	// Park bounding box in base.map tile coords (boundary=0x01 tiles).
	private int _bbMinTx, _bbMinTy, _bbMaxTx, _bbMaxTy;

	// World-space XZ centroid of entrance (0x08) tiles; (-1,-1) = not found.
	private Vector2 _entranceWorld = new( -1, -1 );

	/// <summary>World-space park bounds on the XZ plane (Y=0).</summary>
	public Rect2 ParkWorldBounds
	{
		get
		{
			const float TS = TileGrid.TileWorldSize;
			float xMax = ( _bbMaxTy - _bbMinTy ) * TS;
			float zMin = -( _bbMaxTx - _bbMinTx ) * TS;
			return new Rect2( 0f, zMin, xMax, -zMin );
		}
	}

	public Rect2I TerrainTileBounds => new(
		_bbMinTx,
		_bbMinTy,
		Mathf.Max( 0, _bbMaxTx - _bbMinTx + 1 ),
		Mathf.Max( 0, _bbMaxTy - _bbMinTy + 1 ) );

	/// <summary>World-space XZ position of the park entrance gate centroid.</summary>
	public Vector2 ParkEntranceWorld => _entranceWorld;

	/// <summary>Level that was last successfully loaded.</summary>
	public string CurrentLevel { get; private set; } = "";

	public IGameClock Clock => _clockModule;
	public ILevelAnimationService AnimationService => _animationModule;
	public IParkTerrainRuntime TerrainRuntime => _terrainModule;

	private readonly ObjectRegistry _objectCatalog = new();
	private Dictionary<string, ImageTexture>? _terrainTextureCache;
	private readonly Dictionary<string, Dictionary<string, ImageTexture>> _wadTextureCache =
		new( System.StringComparer.OrdinalIgnoreCase );
	private readonly Dictionary<string, Node3D> _catalogPreviewTemplateByObjectId =
		new( System.StringComparer.OrdinalIgnoreCase );
	private Node3D? _catalogPreviewTemplateRoot;

	/// <summary>
	/// All game objects (rides, shops, features, …) available in the current level.
	/// Populated at load time. Mods may call <see cref="ObjectRegistry.Register"/> to
	/// inject additional objects before the attract UI is opened.
	/// </summary>
	public ObjectRegistry ObjectCatalog => _objectCatalog;

	public LevelLoader()
	{
		_clockModule = new GameClockModule();
		_animationModule = new AnimationRuntimeModule( this );
		_terrainModule = new ParkTerrainRuntime( this, TerrainShader );
		var runtimeAttachmentInstaller = new LevelRuntimeAttachmentInstaller( this );
		_categoryInstaller = new LevelCategoryInstaller( this, new LevelWadInstaller( this, runtimeAttachmentInstaller ) );
		_interactionBinder = new LevelInteractionBinder();
	}

	public override void _Ready() { }

	/// <summary>Frees all spawned children and reloads a different level.</summary>
	public void Reload( string newLevel )
	{
		_animationModule.ResetForReload();
		_compactTerrainAnimations.Clear();
		_unknownConstructAnimations.Clear();
		while ( GetChildCount() > 0 )
			GetChild( 0 ).Free();
		Load( newLevel );
	}

	/// <summary>Sets the camera and context menu parent for all ObjectInteractors in the loaded level.</summary>
	public void EnableObjectInteraction( Camera3D camera, Control? contextMenuParent = null, AnimationDebugWindow? animationWindow = null )
	{
		_interactionCamera = camera;
		_interactionContextMenuParent = contextMenuParent;
		_interactionAnimationWindow = animationWindow;
		GD.Print( "[LevelLoader] Enabling object interactions..." );
		int count = _interactionBinder.Bind( this, camera, contextMenuParent, animationWindow, AnimationService );
		GD.Print( $"[LevelLoader] Found and initialized {count} object interactors" );
	}

	private void BindObjectInteractionRecursive( Node root )
	{
		if ( _interactionCamera == null )
			return;

		_interactionBinder.Bind(
			root,
			_interactionCamera,
			_interactionContextMenuParent,
			_interactionAnimationWindow,
			AnimationService );
	}

	/// <summary>Returns all MeshInstance3D nodes tagged with debug metadata.</summary>
	public List<MeshInstance3D> GetAllPickableInstances()
	{
		var result = new List<MeshInstance3D>();
		CollectMeshInstances( this, result );
		return result;
	}

	private static void CollectMeshInstances( Node node, List<MeshInstance3D> result )
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is MeshInstance3D mi && mi.HasMeta( "dbg_model" ) )
				result.Add( mi );
			CollectMeshInstances( child, result );
		}
	}

	// Called by Main after TpiLoader.Init() — NOT from _Ready().
	public void Load( string levelName )
	{
		_compactTerrainAnimations.Clear();
		_unknownConstructAnimations.Clear();
		_terrainModels.Clear();
		_terrainBrightnessByMapCoord.Clear();
		_parkLockManagedBrightnessTiles.Clear();
		_terrainGlobalBrightnessFactor = 1.0f;
		_terrainTextureCache = null;
		_wadTextureCache.Clear();
		ClearCatalogPreviewCache();
		ClearPlacementTemplateCache();
		_terrainHeightField = null;
		
		_fs = (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
		
		CurrentLevel = levelName;
		GD.Print( $"[LevelLoader] Loading '{levelName}'" );

		var terrainBase = $"levels/{levelName}/terrain.wad";

		// Fonts must be loaded before any WAD spawning so sign renderers can look up font paths.
		if (!_globalFontsLoaded)
		{
			LoadGlobalFonts();
			_globalFontsLoaded = true;
		}

		// Texture cache: sharetex → miscmesh → terrain (last-write-wins)
		var texCache = BuildTerrainTextureCache( levelName, terrainBase );
		_terrainTextureCache = texCache;
		GD.Print( $"[LevelLoader] {texCache.Count} terrain textures cached" );

		// Obstacles
		var obstaclesNode = AddNamedChild( "obstacles" );
		LoadObstacles( $"levels/{levelName}/obstacles", texCache, obstaclesNode );

		// Terrain perimeter mesh (base.MD2 only)
		var terrainNode = AddNamedChild( "terrain" );
		LoadWadMeshes( terrainBase, texCache, terrainNode, "terrain", baseOnly: true, spawnedModels: _terrainModels );

		ComputeBoundingBox( terrainBase );

		// Apply fog colour + ambient/directional light from Standard.sam
		ApplyThemeEngine( levelName );

		// Features (WhichUIType=4 — fixed level structures)
		LoadFeatures( $"levels/{levelName}/features", texCache, AddNamedChild( "features" ) );

		// Rides — IsSpecial=1 only (fixed in level layout, e.g. tour ride)
		LoadRides( $"levels/{levelName}/rides", texCache, AddNamedChild( "rides" ) );

		// Shops — IsSpecial=1 only (fixed scenario shops with known tile positions)
		LoadShops( $"levels/{levelName}/shops", texCache, AddNamedChild( "shops" ) );
		
		// Floor tile grid
		var floorNode = AddNamedChild( "floor" );
		BuildTileFloor( terrainBase, texCache, floorNode );
		TryApplyDiscoveredSaveState();

		// Hoardings — not used by science / water / arabian / wIntro
		bool loadHoardings = levelName is not ("science" or "water" or "arabian" or "wIntro");
		if ( loadHoardings )
			LoadHoardings($"levels/{levelName}/hoarding.wad",
				texCache, AddNamedChild( "hoardings" ) );

		// Music will be loaded on next _Process call to avoid "parent is busy" errors
		_animationModule.QueueMusicLoad( levelName );

		// Populate the object catalog after all WADs are loaded so texture caches
		// are already warm and ResolveCaseInsensitiveCompanionPath works correctly.
		PopulateCatalog( levelName );
		var previewWarmTimer = Stopwatch.StartNew();
		WarmCatalogPreviewCache();
		previewWarmTimer.Stop();
		GD.Print( $"[LevelLoader] Warmed catalog preview cache in {previewWarmTimer.ElapsedMilliseconds} ms" );
		var placementWarmTimer = Stopwatch.StartNew();
		WarmPlacementTemplateCache();
		placementWarmTimer.Stop();
		GD.Print( $"[LevelLoader] Warmed placement template cache in {placementWarmTimer.ElapsedMilliseconds} ms" );
	}

	private void ApplyThemeEngine( string levelName )
	{
		var info = SamLoader.LoadLevel( $"levels/{levelName}" );

		// FogColour is 0x00RRGGBB; light levels are 0xAARRGGBB
		int  fogPacked     = info.FogColour;
		uint ambientPacked = info.AmbientLightLevel;
		uint dirPacked     = info.DirectionalLightLevel;

		var fogColor = new Color(
			( ( fogPacked >> 16 ) & 0xFF ) / 255f,
			( ( fogPacked >>  8 ) & 0xFF ) / 255f,
			(   fogPacked         & 0xFF ) / 255f );

		var ambientColor = new Color(
			( ( ambientPacked >> 16 ) & 0xFF ) / 255f,
			( ( ambientPacked >>  8 ) & 0xFF ) / 255f,
			(   ambientPacked         & 0xFF ) / 255f );

		var dirColor = new Color(
			( ( dirPacked >> 16 ) & 0xFF ) / 255f,
			( ( dirPacked >>  8 ) & 0xFF ) / 255f,
			(   dirPacked         & 0xFF ) / 255f );

		var worldEnv = GetParent().GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" );
		if ( worldEnv?.Environment != null )
		{
			worldEnv.Environment.FogLightColor         = fogColor;
			worldEnv.Environment.AmbientLightSource    = Godot.Environment.AmbientSource.Color;
			worldEnv.Environment.AmbientLightColor     = ambientColor;
			worldEnv.Environment.AmbientLightEnergy    = 1.0f;
			GD.Print( $"[LevelLoader] Fog: #{fogPacked:X6}  Ambient: #{ambientPacked:X8}  Dir: #{dirPacked:X8}" );
		}

		var sun = GetParent().GetNodeOrNull<DirectionalLight3D>( "Sun" );
		if ( sun != null )
		{
			sun.LightColor = dirColor;
			GD.Print( $"[LevelLoader] Sun colour: #{dirPacked:X8}" );
		}
	}

	private Node3D AddNamedChild( string name )
	{
		var node = new Node3D { Name = name };
		AddChild( node );
		return node;
	}

	/// <summary>
	/// Starts all RSE-controlled compact animations that are children of
	/// <paramref name="obstacleNode"/>.  Called by <see cref="ObstacleController"/>.
	/// </summary>
	public void TriggerObstacleAnimation( Node3D obstacleNode )
		=> _animationModule.TriggerObstacleAnimation( obstacleNode );

	/// <summary>
	/// Stops all animations, then resets and plays the one identified by <paramref name="metadataNode"/>.
	/// Used by the debug inspector.
	/// </summary>
	public void PlayAnimation( Node metadataNode )
		=> _animationModule.PlayAnimation( metadataNode );

	/// <summary>Stops a single animation, freezing it at its current frame.</summary>
	public void StopAnimation( Node metadataNode )
		=> _animationModule.StopAnimation( metadataNode );

	/// <summary>Returns true if the animation for <paramref name="metadataNode"/> is currently playing.</summary>
	public bool IsAnimationPlaying( Node metadataNode )
		=> _animationModule.IsAnimationPlaying( metadataNode );

	public bool CanControlAnimation( Node metadataNode )
		=> _animationModule.CanControlAnimation( metadataNode );

	public bool HasAnimationsUnder( Node root )
		=> _animationModule.HasAnimationsUnder( root );

	public bool AreAnyAnimationsPlayingUnder( Node root )
		=> _animationModule.AreAnyAnimationsPlayingUnder( root );

	public void SetAnimationsPlayingUnder( Node root, bool isPlaying )
		=> _animationModule.SetAnimationsPlayingUnder( root, isPlaying );

	private static IEnumerable<T> EnumerateDescendants<T>( Node node ) where T : Node
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is T typed )
				yield return typed;

			foreach ( var nested in EnumerateDescendants<T>( child ) )
				yield return nested;
		}
	}


	private Dictionary<string, ImageTexture> BuildTerrainTextureCache(
		string levelName, string terrainBase )
	{
		var cache = LoadAllTexturesFromWad( ResolveVfsPath( $"levels/{levelName}/sharetex.wad" ) );
		MergeInto( cache, LoadAllTexturesFromWad( ResolveVfsPath( $"levels/{levelName}/sharetex" ) ), overwrite: false );
		MergeInto( cache, LoadAllTexturesFromWad( ResolveWadPath( $"levels/{levelName}/miscmesh.wad" ) ), overwrite: false );
		MergeInto( cache, LoadAllTexturesFromWad( terrainBase ), overwrite: true );
		return cache;
	}


	private static void MergeInto( Dictionary<string, ImageTexture> target,
		Dictionary<string, ImageTexture> source, bool overwrite )
	{
		foreach ( var kv in source )
		{
			if ( overwrite ) target[kv.Key] = kv.Value;
			else             target.TryAdd( kv.Key, kv.Value );
		}
	}
}
