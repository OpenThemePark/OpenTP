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
		GameOptions.EnsureLoaded();
		AddChild( new GamepadControls() );
		if ( GameData.IsConfigured )
		{
			Boot();
			return;
		}

		var wizard = new DataSetupWizard();
		wizard.Done += () =>
		{
			wizard.QueueFree();
			Boot();
		};
		AddChild( wizard );
	}

	// Android's back gesture stands for Escape.
	public override void _Notification( int what )
	{
		if ( what != NotificationWMGoBackRequest )
			return;
		GamepadControls.Press( Key.Escape, true );
		GamepadControls.Press( Key.Escape, false );
	}

	private void Boot()
	{
		using var loading = new LoadingScreen( GetViewport() );

		var window = GetWindow();
		if ( window != null )
		{
			window.FocusExited += OnWindowFocusExited;
			window.FocusEntered += OnWindowFocusEntered;
		}

		var loader = GetNode<LevelLoader>( "LevelLoader" );
		GameData.Activate( loader.LevelName );
		UiText.Load( GameOptions.Language );
		GameOptions.Changed += () => UiText.Load( GameOptions.Language );
		GameData.Changed += () => UiText.Load( GameOptions.Language );

		// All child nodes with VFS access must be driven from here,
		// because Godot fires children's _Ready() before the parent's.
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

		if ( ProjectSettings.GetSetting( "application/run/debug_menu", true ).AsBool() ||
			System.Environment.GetEnvironmentVariable( "OPENTPI_DEBUG_MENU" ) == "1" )
		{
			var debugMenu = new DebugMenu();
			AddChild( debugMenu );
			debugMenu.Init( loader, GetNode<Camera3D>( "Camera" ) );
		}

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
		var loader = GetNode<LevelLoader>( "LevelLoader" );
		if ( _pauseMenu == null || !loader.CurrentLevel.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) )
		{
			// A World park has its own presenter, over the park itself.
			if ( loader.CurrentLevel is not ("menu" or "lobby") )
				loader.CallDeferred( nameof( LevelLoader.PresentPark ) );
			return false;
		}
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
