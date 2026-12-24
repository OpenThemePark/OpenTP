using Godot;
using System.Collections.Generic;

/// <summary>
/// The round dock of the bottom-left corner: the four main actions on a quarter circle
/// (select, path, demolish, first person).
/// </summary>
public sealed partial class IncToolPalette : Control
{
	private static readonly Theme TooltipTheme = BuildTooltipTheme();

	private readonly Dictionary<TerrainCursorTool, TextureButton> _toolButtons = new();
	private ParkCursorController _cursorController = null!;
	private GameUiScale _scale;

	// Distances from the bottom-left corner, in interface units.
	private const float Pivot = 34f, Ring = 100f, Disc = 132f, Size48 = 48f;

	public void Init( GameUiScale scale, ParkCursorController cursorController )
	{
		_scale            = scale;
		_cursorController = cursorController;
		MouseFilter       = MouseFilterEnum.Ignore;
		Build();
		_cursorController.SelectionRestored += () => ShowSelected( TerrainCursorTool.Pointer );
	}

	private void Build()
	{
		AnchorTop = AnchorBottom = 1f;
		OffsetTop = -_scale.F( Pivot + Disc );
		OffsetRight = _scale.F( Pivot + Disc );
		SetZIndex( 200 );

		var group = new ButtonGroup();
		var tools = new[]
		{
			(TerrainCursorTool.Pointer, "tb_pointer",    "Select"),
			(TerrainCursorTool.Path,    "tb_path",       "Path"),
			(TerrainCursorTool.Delete,  "tb_bombdelete", "Delete"),
			(TerrainCursorTool.Camera,  "tb_camera",     "First person camera"),
		};
		for ( int i = 0; i < tools.Length; i++ )
		{
			float angle = Mathf.DegToRad( 90f - i * 30f );
			var centre = new Vector2( Pivot + Ring * Mathf.Cos( angle ), Disc + Pivot - Pivot - Ring * Mathf.Sin( angle ) );
			AddToolButton( group, tools[i].Item1, tools[i].Item2, tools[i].Item3,
				new Vector2( centre.X - Size48 / 2f, centre.Y - Size48 / 2f ) );
		}

		AddHappinessGauge();
		SelectTool( TerrainCursorTool.Pointer, playSound: false );
	}

	// The original gauge, in the hollow of the dock: left 64×128 half of its sprite sheet.
	private void AddHappinessGauge()
	{
		if ( GameUiTextures.Load( "happyguage" ) is not { } sheet )
			return;
		AddChild( new TextureRect
		{
			Texture = new AtlasTexture { Atlas = sheet, Region = new Rect2( 0, 0, 64, 128 ) },
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			Position = _scale.V( 10, Disc + Pivot - 94 ), Size = _scale.V( 46, 90 ),
			MouseFilter = MouseFilterEnum.Ignore,
		} );
	}

	public override void _Draw()
	{
		var pivot = new Vector2( _scale.F( Pivot ), _scale.F( Disc ) );
		DrawCircle( pivot, _scale.F( Disc ), IncHudOverlay.BarColour, antialiased: true );
		DrawArc( pivot, _scale.F( Disc ), -Mathf.Pi / 2f, 0f, 48, IncHudOverlay.EdgeColour, _scale.F( 2 ), true );
	}

	// Delete on the keyboard picks up the demolition tool.
	public override void _UnhandledKeyInput( InputEvent ev )
	{
		if ( ev is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Delete } || !IsVisibleInTree() )
			return;
		SelectTool( TerrainCursorTool.Delete, playSound: true );
		GetViewport()?.SetInputAsHandled();
	}

	private void AddToolButton(
		ButtonGroup group,
		TerrainCursorTool tool, string textureStem, string tooltip, Vector2 at )
	{
		var btn = GameUiTextures.CreateTextureButton( textureStem, _scale.V( Size48, Size48 ), tooltip, toggle: true );
		btn.Name = textureStem;
		btn.Theme = TooltipTheme;
		btn.ButtonGroup = group;
		btn.Position = _scale.V( at.X, at.Y );
		btn.Size = _scale.V( Size48, Size48 );
		btn.Pressed += () =>
		{
			SelectTool( tool, playSound: true );
			(GetTree().Root.FindChild( "GamepadControls", true, false ) as GamepadControls)?.ReturnToPark();
		};
		_toolButtons[tool] = btn;
		AddChild( btn );
	}

	private static Theme BuildTooltipTheme()
	{
		var theme = new Theme();
		var panel = new StyleBoxFlat
		{
			BgColor                = new Color( "0ec0bb" ),
			CornerRadiusTopLeft    = 8,
			CornerRadiusTopRight   = 8,
			CornerRadiusBottomLeft = 8,
			CornerRadiusBottomRight = 8,
			ContentMarginLeft      = 10,
			ContentMarginRight     = 10,
			ContentMarginTop       = 6,
			ContentMarginBottom    = 6,
		};
		theme.SetStylebox( "panel", "TooltipPanel", panel );
		theme.SetColor( "font_color", "TooltipLabel", Colors.White );
		return theme;
	}

	private void SelectTool( TerrainCursorTool tool, bool playSound )
	{
		if ( playSound )
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Toggle );

		_cursorController.SetTool( tool );
		ShowSelected( tool );
	}

	private void ShowSelected( TerrainCursorTool tool )
	{
		foreach ( var (t, btn) in _toolButtons )
			btn.ButtonPressed = t == tool;
	}
}
