using Godot;

/// <summary>
/// CanvasLayer (Layer=21) for the always-visible HUD widgets:
/// tool palette, status bar, compass + date.
/// </summary>
public partial class IncHudOverlay : CanvasLayer
{
	public void Init( GameUiContext context, ParkCursorController cursorController )
	{
		var scale = new GameUiScale( context.UiScale );
		Name        = "IncHudOverlay";
		Layer       = 21;
		ProcessMode = ProcessModeEnum.Always;

		var root = new Control();
		root.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild( root );

		var toolPalette = new IncToolPalette();
		root.AddChild( toolPalette );
		toolPalette.Init( scale, cursorController );

		var statusWidget = new IncStatusWidget();
		root.AddChild( statusWidget );
		statusWidget.Init( scale, context.Loader );

		var compassWidget = new IncCompassWidget();
		root.AddChild( compassWidget );
		compassWidget.Init( scale, context );
	}
}
