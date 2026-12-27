using Godot;
using System.Collections.Generic;

/// <summary>Mouse shortcuts occupy the same space as the controller prompts.</summary>
public sealed partial class IncToolPalette : HBoxContainer
{
	private readonly Dictionary<TerrainCursorTool, Button> _buttons = new();
	private ParkCursorController _cursor = null!;

	public void Init( GameUiScale scale, ParkCursorController cursorController )
	{
		AddToGroup( "park_tool_palette" );
		_cursor = cursorController;
		MouseFilter = MouseFilterEnum.Ignore;
		AnchorTop = AnchorBottom = 1;
		AnchorRight = 0.41f;
		OffsetLeft = scale.F( 6 );
		OffsetTop = -scale.F( IncHudOverlay.BarHeight - 5 );
		OffsetBottom = -scale.F( 5 );
		var group = new ButtonGroup();
		bool fr = GameOptions.Language == GameLanguage.French;
		foreach ( var (tool, label) in new[]
		{
			(TerrainCursorTool.Pointer, fr ? "Sélection" : "Select"),
			(TerrainCursorTool.Path, fr ? "Chemin" : "Path"),
			(TerrainCursorTool.Delete, fr ? "Détruire" : "Demolish"),
			(TerrainCursorTool.Camera, fr ? "Caméscope" : "Camcorder"),
		} )
		{
			var button = new Button { Text = label, Flat = true, ToggleMode = true, ButtonGroup = group,
				FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill,
				MouseDefaultCursorShape = CursorShape.PointingHand };
			button.AddThemeFontSizeOverride( "font_size", scale.I( 12 ) );
			button.AddThemeColorOverride( "font_pressed_color", UiTheme.Color( "bottom_bar/button_font_pressed_color" ) );
			button.Pressed += () => SelectTool( tool, true );
			_buttons[tool] = button;
			AddChild( button );
		}
		_cursor.SelectionRestored += () => _buttons[TerrainCursorTool.Pointer].ButtonPressed = true;
		_buttons[TerrainCursorTool.Pointer].ButtonPressed = true;
	}

	public override void _UnhandledKeyInput( InputEvent ev )
	{
		if ( ev is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Delete } ||
			UiWindowStack.BlocksCamera || GetTree().Paused ) return;
		SelectTool( TerrainCursorTool.Delete, true );
		GetViewport().SetInputAsHandled();
	}

	internal void SelectTool( TerrainCursorTool tool, bool playSound )
	{
		if ( playSound ) UiSoundPlayer.Play( UiSoundPlayer.UiSound.Toggle );
		_cursor.SetTool( tool );
		_buttons[tool].ButtonPressed = true;
	}
}
