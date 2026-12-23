using Godot;
using System.Collections.Generic;

/// <summary>
/// Left-side vertical tool palette: pointer, path, delete, camera, postcard.
/// Extends VBoxContainer so buttons stack natively — mirrors the original palette layout.
/// </summary>
public sealed partial class IncToolPalette : VBoxContainer
{
	private static readonly Theme TooltipTheme = BuildTooltipTheme();

	private readonly Dictionary<TerrainCursorTool, TextureButton> _toolButtons = new();
	private ParkCursorController _cursorController = null!;
	private GameUiScale _scale;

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
		// Place the palette in the bottom-left corner with a fixed size.
		AnchorLeft   = 0f; AnchorRight  = 0f;
		AnchorTop    = 1f; AnchorBottom = 1f;
		OffsetLeft   = _scale.F( 8 );
		OffsetRight  = _scale.F( 8 + 48 );
		OffsetBottom = -_scale.F( 28 );
		OffsetTop    = -_scale.F( 28 + 5 * 48 + 4 * 4 );
		SetZIndex( 200 );

		AddThemeConstantOverride( "separation", _scale.I( 4 ) );

		var group = new ButtonGroup();
		AddToolButton( group, TerrainCursorTool.Pointer,  "tb_pointer",    "Pointer" );
		AddToolButton( group, TerrainCursorTool.Path,     "tb_path",       "Path" );
		AddToolButton( group, TerrainCursorTool.Delete,   "tb_bombdelete", "Delete" );
		AddToolButton( group, TerrainCursorTool.Camera,   "tb_camera",     "First person camera" );
		AddToolButton( group, TerrainCursorTool.Postcard, "tb_postcard",   "Postcard" );

		SelectTool( TerrainCursorTool.Pointer, playSound: false );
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
		TerrainCursorTool tool, string textureStem, string tooltip )
	{
		var btn = GameUiTextures.CreateTextureButton( textureStem, _scale.V( 48, 48 ), tooltip, toggle: true );
		btn.Theme = TooltipTheme;
		btn.ButtonGroup = group;
		btn.Pressed += () =>
		{
			SelectTool( tool, playSound: true );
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
