using Godot;
using System;

/// <summary>
/// The panel that closes a park. A click two seconds later, or Escape, dismisses it
/// (0050ACE0, 0050AE00).
/// </summary>
public sealed partial class GameEndScreen : CanvasLayer
{
	private const double ClickDelaySeconds = 2.0;
	private readonly string _text;
	private readonly Action _dismissed;
	private double _shown;

	public GameEndScreen( string text, Action dismissed )
	{
		_text = text;
		_dismissed = dismissed;
		Name = "GameEndScreen";
		Layer = 90;
	}

	public override void _Ready()
	{
		var screen = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
		screen.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		screen.GuiInput += OnClick;
		AddChild( screen );

		// Near the top, clear of the gates the camera frames.
		var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		centre.SetAnchorsPreset( Control.LayoutPreset.TopWide );
		centre.OffsetTop = 90;
		centre.OffsetBottom = 290;
		screen.AddChild( centre );
		// Lettered like the pause menu's title.
		var label = new Label { Text = _text, HorizontalAlignment = HorizontalAlignment.Center };
		if ( PauseMenu.LoadBiglaFont() is { } font )
			label.AddThemeFontOverride( "font", font );
		label.AddThemeFontSizeOverride( "font_size", 120 );
		label.AddThemeColorOverride( "font_color", Colors.Yellow );
		label.AddThemeColorOverride( "font_outline_color", Colors.Black );
		label.AddThemeConstantOverride( "outline_size", 12 );
		centre.AddChild( label );
	}

	public override void _Process( double delta ) => _shown += delta;

	private void OnClick( InputEvent input )
	{
		if ( input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } && _shown > ClickDelaySeconds )
			Dismiss();
	}

	public override void _Input( InputEvent input )
	{
		if ( input is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false } )
		{
			GetViewport().SetInputAsHandled();
			Dismiss();
		}
	}

	private void Dismiss()
	{
		SetProcessInput( false );
		_dismissed();
		QueueFree();
	}
}
