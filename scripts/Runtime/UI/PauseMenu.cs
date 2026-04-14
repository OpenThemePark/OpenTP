using Godot;

/// <summary>
/// ESC → pause/resume.  Only Resume and Quit are wired; others are greyed out.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
	private Control _root = null!;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Layer       = 100;

		// Root control — toggled visible/hidden
		_root = new Control();
		_root.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		_root.Visible = false;
		AddChild( _root );

		// Semi-transparent dark overlay
		var overlay = new ColorRect();
		overlay.Color = new Color( 0f, 0f, 0f, 0.55f );
		overlay.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		_root.AddChild( overlay );

		// Centred column
		var center = new CenterContainer();
		center.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		_root.AddChild( center );

		var vbox = new VBoxContainer();
		vbox.AddThemeConstantOverride( "separation", 14 );
		vbox.Alignment = BoxContainer.AlignmentMode.Center;
		center.AddChild( vbox );

		AddItem( vbox, "Resume",  () => SetPaused( false ) );
		AddItem( vbox, "Save",    null );
		AddItem( vbox, "Load",    null );
		AddItem( vbox, "Options", null );
		AddItem( vbox, "Quit",    () => GetTree().Quit() );
	}

	private void AddItem( VBoxContainer parent, string label, System.Action? action )
	{
		var btn = new Button();
		btn.Text               = label;
		btn.CustomMinimumSize  = new Vector2( 280, 54 );
		btn.Flat               = true;
		btn.MouseDefaultCursorShape = Control.CursorShape.PointingHand;

		btn.AddThemeFontSizeOverride( "font_size", 30 );

		// Transparent normal / subtle hover highlight
		var transparent = new StyleBoxFlat { BgColor = new Color( 0, 0, 0, 0 ) };
		var hover        = new StyleBoxFlat
		{
			BgColor                   = new Color( 1, 1, 1, 0.07f ),
			CornerRadiusTopLeft       = 6,
			CornerRadiusTopRight      = 6,
			CornerRadiusBottomLeft    = 6,
			CornerRadiusBottomRight   = 6,
		};
		btn.AddThemeStyleboxOverride( "normal",  transparent );
		btn.AddThemeStyleboxOverride( "hover",   hover );
		btn.AddThemeStyleboxOverride( "pressed", hover );
		btn.AddThemeStyleboxOverride( "focus",   transparent );

		btn.AddThemeColorOverride( "font_color",         new Color( 1,    1,    1    ) );
		btn.AddThemeColorOverride( "font_hover_color",   new Color( 1,    0.85f, 0.3f ) );
		btn.AddThemeColorOverride( "font_pressed_color", new Color( 0.9f, 0.7f, 0.2f ) );
		if ( action != null )
		{
			btn.Pressed += action.Invoke;
		}
		else
		{
			btn.Disabled = true;
			btn.MouseDefaultCursorShape = Control.CursorShape.Arrow;
			btn.AddThemeColorOverride( "font_color", new Color( 1f, 1f, 1f, 0.35f ) );
		}
		parent.AddChild( btn );
	}

	public override void _UnhandledInput( InputEvent e )
	{
		if ( e is InputEventKey key && key.Pressed && !key.Echo
		     && key.Keycode == Key.Escape )
		{
			SetPaused( !GetTree().Paused );
			GetViewport().SetInputAsHandled();
		}
	}

	private void SetPaused( bool paused )
	{
		GetTree().Paused = paused;
		_root.Visible    = paused;
	}
}
