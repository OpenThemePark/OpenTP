using Godot;

public partial class Main : Node3D
{
	public override void _Ready()
	{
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

		// All child nodes with VFS access must be driven from here,
		// because Godot fires children's _Ready() before the parent's.
		var loader = GetNode<LevelLoader>( "LevelLoader" );
		GD.Print( "[Main] Starting level load" );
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

		if ( parkCamNode is ParkCamera parkCam )
			parkCam.SetParkBounds( loader.ParkWorldBounds, loader.ParkEntranceWorld );

		GetNode<SkyBox>( "SkyBox" ).Spawn();

		// Pause menu — ESC to open/close.
		AddChild( new PauseMenu() );

		// Bottom build bar / attract browser.
		var buildHud = new ParkBuildHud();
		AddChild( buildHud );
		buildHud.Init( loader );

		var animationDebugWindow = new AnimationDebugWindow();
		AddChild( animationDebugWindow );
		animationDebugWindow.Init( loader );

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

		// Debug overlay — F1 to show/hide.
		var debugMenu = new DebugMenu();
		AddChild( debugMenu );
		debugMenu.Init( loader, GetNode<Camera3D>( "Camera" ) );

		// wIntro has a camera flyover intro sequence
		if ( loader.LevelName.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) )
		{
			var camera = GetNode<Camera3D>( "Camera" );
			var intro  = new CameraIntro();
			AddChild( intro );
			intro.Play( camera );
		}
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
}
