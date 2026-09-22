using Godot;

public partial class Main : Node3D
{
	[Export]
	public ThemeParkGameUiStyle GameUiStyle { get; set; } = ThemeParkGameUiStyle.ThemeParkInc;

	[Export( PropertyHint.Range, "100,300,1" )]
	public int UiScalePercent { get; set; } = 200;

	private bool _musicPausedForWindowFocus;

	public override void _Ready()
	{
		GameOptions.EnsureLoaded();

		var window = GetWindow();
		if ( window != null )
		{
			window.FocusExited += OnWindowFocusExited;
			window.FocusEntered += OnWindowFocusEntered;
		}

		var envPath  = System.Environment.GetEnvironmentVariable( "OPENTPI_DATA" );
		var dataPath = !string.IsNullOrEmpty( envPath )
			? envPath
			: System.IO.Path.GetFullPath(
				System.IO.Path.Combine(
					ProjectSettings.GlobalizePath( "res://" ), "OGData", "Data" ) );

		GD.Print( $"[Main] Data path: {dataPath}" );

		if ( !System.IO.Directory.Exists( dataPath ) )
		{
			GD.PrintErr( $"[Main] Game data not found at: {dataPath}" );
			GD.PrintErr( "[Main] Set OPENTPI_DATA env var to your Theme Park Inc Data/ folder." );
			return;
		}

		TpiLoader.Init( dataPath );
		UiText.Load( GameOptions.Language );
		GameOptions.Changed += () => UiText.Load( GameOptions.Language );

		// All child nodes with VFS access must be driven from here,
		// because Godot fires children's _Ready() before the parent's.
		var loader = GetNode<LevelLoader>( "LevelLoader" );
		loader.Load( loader.LevelName );

		// Give the park camera its world-space bounds so it can constrain panning.
		Camera3D? parkCamNode = null;
		try
		{
			parkCamNode = GetNode<Camera3D>( "Camera" );
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[Main] ERROR getting Camera node: {ex.Message}" );
			// Try to find it by type as fallback
			parkCamNode = FindFirstNodeOfType<ParkCamera>( this );
			if ( parkCamNode != null )
			{
				GD.Print( "[Main] Found ParkCamera via type search" );
			}
		}

		var parkCamera = parkCamNode as ParkCamera;
		if ( parkCamera != null )
		{
			parkCamera.SetTerrainHeightSource( loader );
			parkCamera.SetParkBounds( loader.ParkWorldBounds, loader.ParkEntranceWorld );
		}

		var camcorderCamera = FindFirstNodeOfType<CamcorderCamera>( this ) ?? CreateCamcorderCamera();
		camcorderCamera.SetTerrainHeightSource( loader );
		camcorderCamera.SetParkBounds( loader.ParkWorldBounds );

		GetNode<SkyBox>( "SkyBox" ).Spawn();

		// Pause controls: P for quick pause overlay, ESC for full pause menu.
		AddChild( new PauseMenu() );

		var animationDebugWindow = new AnimationDebugWindow();
		AddChild( animationDebugWindow );
		animationDebugWindow.Init( loader.AnimationService );

		// Enable object interaction (hover, click, context menu)
		GD.Print( "[Main] Enabling object interaction..." );
		if ( parkCamNode != null )
		{
			loader.EnableObjectInteraction( parkCamNode, null, animationDebugWindow );
			GD.Print( "[Main] Object interaction enabled with camera" );
		}
		else
		{
			GD.PrintErr( "[Main] ERROR: Camera node not found, object interaction will not work" );
		}

		var gameUiRoot = new GameUiRoot();
		AddChild( gameUiRoot );
		gameUiRoot.Init(
			new GameUiContext
			{
				Root = this,
				Loader = loader,
				Clock = loader.Clock,
				Animations = loader.AnimationService,
				Terrain = loader.TerrainRuntime,
				ParkCamera = parkCamera,
				CamcorderCamera = camcorderCamera,
				UiScale = Mathf.Clamp( UiScalePercent, 100, 300 ) / 100f,
			},
			GameUiStyle );

		// Debug overlay — F1 to show/hide.
		var debugLightningSimulator = new DebugLightningSimulator();
		AddChild( debugLightningSimulator );
		var debugPrecipitationSimulator = new DebugPrecipitationSimulator();
		AddChild( debugPrecipitationSimulator );
		var debugMenu = new DebugMenu();
		AddChild( debugMenu );
		debugMenu.Init( loader, GetNode<Camera3D>( "Camera" ), debugLightningSimulator, debugPrecipitationSimulator );

		GameOptions.Apply( GetTree().Root );

		// wIntro has a camera flyover intro sequence
		if ( loader.LevelName.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) )
		{
			var camera = GetNode<Camera3D>( "Camera" );
			var intro  = new CameraIntro();
			AddChild( intro );
			intro.Play( camera );
			return;
		}

		if ( parkCamera != null && loader.TryGetShowcaseGameMode( out int gameMode ) )
			loader.PlayShowcaseAnim( gameMode, parkCamera );
	}

	private T? FindFirstNodeOfType<T>( Node root ) where T : Node
	{
		if ( root is T result )
			return result;

		foreach ( var child in root.GetChildren() )
		{
			var found = FindFirstNodeOfType<T>( child );
			if ( found != null )
				return found;
		}

		return null;
	}

	private CamcorderCamera CreateCamcorderCamera()
	{
		var camcorder = new CamcorderCamera
		{
			Name = "CamcorderCamera",
			Current = false,
		};
		AddChild( camcorder );
		return camcorder;
	}

	private void OnWindowFocusExited()
	{
		var musicPlayer = FindFirstNodeOfType<MusicPlayer>( this );
		if ( musicPlayer != null && musicPlayer.IsPlaying && !musicPlayer.IsPaused )
		{
			musicPlayer.Pause();
			_musicPausedForWindowFocus = true;
		}
	}

	private void OnWindowFocusEntered()
	{
		if ( !_musicPausedForWindowFocus )
			return;

		var musicPlayer = FindFirstNodeOfType<MusicPlayer>( this );
		if ( musicPlayer != null )
			musicPlayer.Resume();

		_musicPausedForWindowFocus = false;
	}
}
