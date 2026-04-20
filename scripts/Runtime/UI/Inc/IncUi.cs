using Godot;

/// <summary>
/// Root coordinator for the Theme Park Inc UI.
/// Creates and wires: audio, build layer, cursor controller, HUD overlay.
/// </summary>
public partial class IncUi : Node
{
	public void Init( GameUiContext context )
	{
		Name        = "IncUi";
		ProcessMode = ProcessModeEnum.Always;

		var soundPlayer = new UiSoundPlayer();
		AddChild( soundPlayer );

		var buildLayer = new IncBuildLayer();
		AddChild( buildLayer );
		buildLayer.Init( context.Loader, context.UiScale );

		var cursorController = new ParkCursorController();
		AddChild( cursorController );
		cursorController.Init( context, buildLayer );
		buildLayer.BindCursorController( cursorController );

		var hudOverlay = new IncHudOverlay();
		AddChild( hudOverlay );
		hudOverlay.Init( context, cursorController );
	}
}
