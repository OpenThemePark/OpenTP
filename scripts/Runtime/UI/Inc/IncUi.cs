using Godot;

/// <summary>
/// Root coordinator for the Theme Park Inc UI.
/// Creates and wires: audio, build layer, cursor controller, HUD overlay.
/// </summary>
public partial class IncUi : Node
{
	internal ParkCursorController Cursor { get; private set; } = null!;
	private float _barPixels;
	/// <summary>Height the bar takes on the park's screen.</summary>
	internal float BarPixels => SecondScreen.Instance?.Active == true ? 0 : _barPixels;
	internal IncBuildLayer Build { get; private set; } = null!;

	public void Init( GameUiContext context )
	{
		Name        = "IncUi";
		AddToGroup( "park_inc_ui" );
		_barPixels = new GameUiScale( context.UiScale ).F( IncHudOverlay.BarHeight );
		ProcessMode = ProcessModeEnum.Always;

		var soundPlayer = new UiSoundPlayer();
		AddChild( soundPlayer );

		var buildLayer = Build = new IncBuildLayer();
		AddChild( buildLayer );
		buildLayer.Init( context.Loader, context.UiScale );

		var cursorController = Cursor = new ParkCursorController();
		AddChild( cursorController );
		cursorController.Init( context, buildLayer );
		buildLayer.BindCursorController( cursorController );

		var hudOverlay = new IncHudOverlay();
		AddChild( hudOverlay );
		hudOverlay.Init( context, cursorController );
	}
}
