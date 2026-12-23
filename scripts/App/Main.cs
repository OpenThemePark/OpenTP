using Godot;

public partial class Main : Node3D
{
	[Export]
	public ThemeParkGameUiStyle GameUiStyle { get; set; } = ThemeParkGameUiStyle.ThemeParkInc;

	[Export( PropertyHint.Range, "100,300,1" )]
	public int UiScalePercent { get; set; } = 200;

	/// <summary>Play the park's camera flight on arrival (--cameraIntro true).</summary>
	[Export]
	public bool ArrivalCamera { get; set; }

	private bool _musicPausedForWindowFocus;
	private PauseMenu? _pauseMenu;
	private CameraIntro? _intro;

	public override void _Ready()
	{
		using var loading = new LoadingScreen( GetViewport() );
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

		TpiLoader.Init( dataPath, GameOptions.DisabledMods );
		UiText.Load( GameOptions.Language );
		GameOptions.Changed += () => UiText.Load( GameOptions.Language );

		// All child nodes with VFS access must be driven from here,
		// because Godot fires children's _Ready() before the parent's.
		var loader = GetNode<LevelLoader>( "LevelLoader" );
		loader.LoadWithProgress( loader.LevelName, loading );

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

		AddChild( new ParkLighting { Name = "ParkLighting" } );

		// Pause controls: P for quick pause overlay, ESC for full pause menu.
		var pauseMenu = new PauseMenu();
		AddChild( pauseMenu );
		pauseMenu.Init( loader );
		_pauseMenu = pauseMenu;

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
		var debugMenu = new DebugMenu();
		AddChild( debugMenu );
		debugMenu.Init( loader, GetNode<Camera3D>( "Camera" ) );

		GameOptions.Apply( GetTree().Root );
		loading.Draw( 100 );

		if ( StartLevelIntro() )
			return;

		if ( ArrivalCamera )
			loader.PlayArrivalCamera();
	}

	// wIntro has a camera flyover intro sequence. It runs at startup and after a level change.
	internal bool StartLevelIntro()
	{
		if ( IsInstanceValid( _intro ) )
			_intro!.Free();
		_intro = null;
		if ( _pauseMenu == null || !GetNode<LevelLoader>( "LevelLoader" ).CurrentLevel.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) )
			return false;
		_intro = new CameraIntro();
		AddChild( _intro );
		_intro.Completed += _pauseMenu.ShowIntroFiles;
		_intro.Play( GetNode<Camera3D>( "Camera" ) );
		return true;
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
