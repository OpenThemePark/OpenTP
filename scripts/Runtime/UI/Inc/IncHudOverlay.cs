using Godot;

/// <summary>
/// CanvasLayer (Layer=21) for the always-visible HUD: the bottom bar, its round action dock,
/// money and date, and the camera buttons. The category buttons sit on the bar from
/// <see cref="IncBuildLayer"/>, above its windows.
/// </summary>
public partial class IncHudOverlay : CanvasLayer
{
	/// <summary>Height of the bottom bar in interface units.</summary>
	public const float BarHeight = 62f;
	internal static readonly Color BarColour = new( 0.05f, 0.17f, 0.30f, 0.94f );
	internal static readonly Color EdgeColour = new( "5fb4e8" );

	private GameUiContext _context = null!;
	private Control _bar = null!;

	public void Init( GameUiContext context, ParkCursorController cursorController )
	{
		var scale = new GameUiScale( context.UiScale );
		_context    = context;
		Name        = "IncHudOverlay";
		Layer       = 21;
		ProcessMode = ProcessModeEnum.Always;

		var root = new Control();
		root.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		root.MouseFilter = Control.MouseFilterEnum.Ignore;
		AddChild( root );

		// Everything but the dock, which also leaves the first person view.
		_bar = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		_bar.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.FullRect );
		root.AddChild( _bar );

		// Stops clicks, so nothing is built under the bar.
		var strip = new Panel { AnchorTop = 1f, AnchorBottom = 1f, AnchorRight = 1f, OffsetTop = -scale.F( BarHeight ) };
		var style = new StyleBoxFlat { BgColor = BarColour, BorderColor = EdgeColour, BorderWidthTop = scale.I( 2 ) };
		strip.AddThemeStyleboxOverride( "panel", style );
		_bar.AddChild( strip );

		var statusWidget = new IncStatusWidget();
		_bar.AddChild( statusWidget );
		statusWidget.Init( scale, context );

		var cluster = new IncCameraCluster();
		_bar.AddChild( cluster );
		cluster.Init( scale, context, OpenGameMenu );

		var toolPalette = new IncToolPalette();
		root.AddChild( toolPalette );
		toolPalette.Init( scale, cursorController );
	}

	public override void _Process( double delta )
		=> _bar.Visible = _context.CamcorderCamera?.Current != true;

	private void OpenGameMenu() => Find<PauseMenu>( GetTree().Root )?.OpenGameMenu();

	private static T? Find<T>( Node node ) where T : Node
	{
		if ( node is T found )
			return found;
		foreach ( var child in node.GetChildren() )
			if ( Find<T>( child ) is { } inner )
				return inner;
		return null;
	}
}
