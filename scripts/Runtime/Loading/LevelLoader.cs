using Godot;
using System.Collections.Generic;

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
public partial class LevelLoader : Node3D
{
	[Export(PropertyHint.Enum, "science,water,arabian,jungle,hallow,fantasy,space,wIntro,demo")]
	public string LevelName { get; set; } = "science";

	[Export(PropertyHint.Enum, "16,32,64")]
	public int PixelsPerTile { get; set; } = 32;

	[Export]
	public float CompactAnimationDebugDeformationScale { get; set; } = 1.0f;

	[Export]
	public bool CompactAnimationShowDebugMarkers { get; set; } = true;

	[Export]
	public float CompactAnimationDebugMarkerSize { get; set; } = 3.0f;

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

	private static readonly Shader TerrainShader =
		GD.Load<Shader>( "res://shaders/terrain.gdshader" );

	private static readonly Shader WaterSurfaceShader =
		GD.Load<Shader>( "res://shaders/terrain_water.gdshader" );

	private OpenTPW.BaseFileSystem _fs = null!;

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

	/// <summary>World-space XZ position of the park entrance gate centroid.</summary>
	public Vector2 ParkEntranceWorld => _entranceWorld;

	/// <summary>Level that was last successfully loaded.</summary>
	public string CurrentLevel { get; private set; } = "";

	public override void _Ready() { }

	/// <summary>Frees all spawned children and reloads a different level.</summary>
	public void Reload( string newLevel )
	{
		_compactTerrainAnimations.Clear();
		while ( GetChildCount() > 0 )
			GetChild( 0 ).Free();
		Load( newLevel );
	}

	/// <summary>Sets the camera and context menu parent for all ObjectInteractors in the loaded level.</summary>
	public void EnableObjectInteraction( Camera3D camera, Control? contextMenuParent = null, AnimationDebugWindow? animationWindow = null )
	{
		GD.Print( "[LevelLoader] Enabling object interactions..." );
		int count = 0;
		SetCameraOnInteractors( this, camera, contextMenuParent, animationWindow, ref count );
		GD.Print( $"[LevelLoader] Found and initialized {count} object interactors" );
	}

	private void SetCameraOnInteractors( Node node, Camera3D camera, Control? contextMenuParent, AnimationDebugWindow? animationWindow, ref int count )
	{
		if ( node is ObjectInteractor interactor )
		{
			interactor.Camera = camera;
			interactor.ContextMenuParent = contextMenuParent;
			interactor.Loader = this;
			interactor.AnimationWindow = animationWindow;
			count++;
			GD.Print( $"[LevelLoader] Set camera on interactor: {node.GetParent()?.Name}" );
		}

		foreach ( var child in node.GetChildren() )
		{
			SetCameraOnInteractors( child, camera, contextMenuParent, animationWindow, ref count );
		}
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
		
		_fs = (OpenTPW.BaseFileSystem)OpenTPW.Common.GlobalNamespace.FileSystem;
		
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
		GD.Print( $"[LevelLoader] {texCache.Count} terrain textures cached" );

		// Obstacles
		var obstaclesNode = AddNamedChild( "obstacles" );
		LoadObstacles( $"levels/{levelName}/obstacles", texCache, obstaclesNode );

		// Terrain perimeter mesh (base.MD2 only)
		var terrainNode = AddNamedChild( "terrain" );
		LoadWadMeshes( terrainBase, texCache, terrainNode, "terrain", baseOnly: true );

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

		// Hoardings — not used by science / water / arabian / wIntro
		bool loadHoardings = levelName is not ("science" or "water" or "arabian" or "wIntro");
		if ( loadHoardings )
			LoadHoardings($"levels/{levelName}/hoarding.wad",
				texCache, AddNamedChild( "hoardings" ) );

		// Music will be loaded on next _Process call to avoid "parent is busy" errors
		_deferredMusicLevel = levelName;
		_musicLoaded = false;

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
	{
		if ( !EnableAnimations )
		{
			GD.Print( $"[LevelLoader] TriggerObstacleAnimation '{obstacleNode.Name}': skipped because EnableAnimations=false" );
			return;
		}

		int triggered = 0;
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( !anim.IsRseControlled || anim.HasCompleted ) continue;
			if ( !IsDescendantOf( anim.Instance, obstacleNode ) ) continue;
			anim.IsPlaying   = true;
			anim.ElapsedMs   = 0;
			anim.HasCompleted = false;
			triggered++;
		}
		GD.Print( $"[LevelLoader] TriggerObstacleAnimation '{obstacleNode.Name}': started {triggered} animation(s)" );
	}

	/// <summary>
	/// Stops all animations, then resets and plays the one identified by <paramref name="metadataNode"/>.
	/// Used by the debug inspector.
	/// </summary>
	public void PlayAnimation( Node metadataNode )
	{
		// TextureSwapAnimator — simple toggle.
		if ( metadataNode is TextureSwapAnimator tsa )
		{
			if ( !AnimatingTextures )
				return;
			tsa.IsPlaying = true;
			return;
		}

		if ( !EnableAnimations )
			return;

		foreach ( var anim in _compactTerrainAnimations )
			anim.IsPlaying = false;

		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != metadataNode ) continue;
			anim.CurrentFrame = 0;
			anim.ElapsedMs    = 0;
			anim.HasCompleted = false;
			anim.IsPlaying    = true;
			anim.ShouldLoop   = false; // inspector: play once
			return;
		}
	}

	/// <summary>Stops a single animation, freezing it at its current frame.</summary>
	public void StopAnimation( Node metadataNode )
	{
		if ( metadataNode is TextureSwapAnimator tsa )
		{
			tsa.IsPlaying = false;
			return;
		}

		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != metadataNode ) continue;
			anim.IsPlaying = false;
			return;
		}
	}

	/// <summary>Returns true if the animation for <paramref name="metadataNode"/> is currently playing.</summary>
	public bool IsAnimationPlaying( Node metadataNode )
	{
		if ( metadataNode is TextureSwapAnimator tsa )
			return AnimatingTextures && tsa.IsPlaying;

		if ( !EnableAnimations )
			return false;

		foreach ( var anim in _compactTerrainAnimations )
			if ( anim.MetadataNode == metadataNode )
				return anim.IsPlaying;
		return false;
	}

	public bool CanControlAnimation( Node metadataNode )
	{
		if ( metadataNode is TextureSwapAnimator )
			return AnimatingTextures;

		if ( !EnableAnimations )
			return false;

		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode == metadataNode )
				return true;
		}

		return false;
	}

	public bool HasAnimationsUnder( Node root )
	{
		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode == root || IsDescendantOf( anim.MetadataNode, root ) || IsDescendantOf( anim.Instance, root ) )
				return true;
		}

		foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( root ) )
			return true;

		return false;
	}

	public bool AreAnyAnimationsPlayingUnder( Node root )
	{
		if ( EnableAnimations )
		{
			foreach ( var anim in _compactTerrainAnimations )
			{
				if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
					continue;
				if ( anim.IsPlaying )
					return true;
			}
		}

		if ( !AnimatingTextures )
			return false;

		foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( root ) )
		{
			if ( textureAnimator.IsPlaying )
				return true;
		}

		return false;
	}

	public void SetAnimationsPlayingUnder( Node root, bool isPlaying )
	{
		bool compactIsPlaying = EnableAnimations && isPlaying;
		bool textureIsPlaying = AnimatingTextures && isPlaying;

		foreach ( var anim in _compactTerrainAnimations )
		{
			if ( anim.MetadataNode != root && !IsDescendantOf( anim.MetadataNode, root ) && !IsDescendantOf( anim.Instance, root ) )
				continue;

			anim.IsPlaying = compactIsPlaying;
			if ( compactIsPlaying )
				anim.HasCompleted = false;
		}

		foreach ( var textureAnimator in EnumerateDescendants<TextureSwapAnimator>( root ) )
			textureAnimator.IsPlaying = textureIsPlaying;
	}

	private static bool IsDescendantOf( Node node, Node ancestor )
	{
		var cur = node.GetParent();
		while ( cur != null )
		{
			if ( cur == ancestor ) return true;
			cur = cur.GetParent();
		}
		return false;
	}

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
