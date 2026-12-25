using System.Linq;
using Godot;

/// <summary>
/// CanvasLayer (Layer=21) for the always-visible HUD: the bottom bar, tool shortcuts,
/// money and date, and the game menu. The category buttons sit on the bar from
/// <see cref="IncBuildLayer"/>, above its windows.
/// </summary>
public partial class IncHudOverlay : CanvasLayer
{
	/// <summary>Height of the bottom bar in interface units.</summary>
	public const float BarHeight = 45f;
	internal static readonly Color BarColour = new( 0.05f, 0.17f, 0.30f, 0.94f );
	internal static readonly Color EdgeColour = new( "5fb4e8" );

	private GameUiContext _context = null!;
	private Control _bar = null!;
	private Control[] _docked = System.Array.Empty<Control>();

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

		// Hide the park HUD in first person.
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
		cluster.Init( scale, OpenGameMenu );

		var toolPalette = new IncToolPalette();
		_bar.AddChild( toolPalette );
		toolPalette.Init( scale, cursorController );

		// With a lower screen, only the money and the date stay over the park.
		// Under the buttons docked before it.
		SecondScreen.Dock( this, strip, docked => { if ( docked ) strip.GetParent().MoveChild( strip, 1 ); } );
		SecondScreen.Dock( this, cluster );
		// A row of its own above the category buttons: they share one strip on the park's screen.
		SecondScreen.Dock( this, toolPalette, docked =>
		{
			float raise = docked ? scale.F( BarHeight ) : 0;
			toolPalette.AnchorRight = docked ? 1 : 0.41f;
			toolPalette.OffsetTop = -scale.F( BarHeight - 5 ) - raise;
			toolPalette.OffsetBottom = -scale.F( 5 ) - raise;
			foreach ( var button in toolPalette.GetChildren().OfType<Button>() )
				button.Flat = !docked;
		} );
		if ( SecondScreen.Instance is { } screen )
		{
			void Arrange()
			{
				float shift = screen.Active ? scale.F( 170 ) : 0;
				statusWidget.OffsetLeft = scale.F( 178 ) - shift;
				statusWidget.OffsetRight = scale.F( 306 ) - shift;
			}
			screen.Changed += Arrange;
			TreeExiting += () => screen.Changed -= Arrange;
			Arrange();
		}
		_docked = new Control[] { strip, cluster };
	}

	public override void _Process( double delta )
	{
		_bar.Visible = _context.CamcorderCamera?.Current != true;
		// Docked pieces have left the bar, and its visibility with it.
		foreach ( var piece in _docked )
			piece.Visible = _bar.Visible;
	}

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
