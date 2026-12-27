using Godot;

/// <summary>
/// The intro's one action, bottom right: held for two seconds to skip, with a gauge around
/// the button, or pressed once to continue. Enter, Space, the pad's confirm button and a
/// finger or the mouse on the prompt all count.
/// </summary>
public sealed partial class IntroPrompt : Control
{
	[Signal] public delegate void PressedEventHandler();

	private const float Height = 92, Icon = 56, Margin = 44, HoldSeconds = 2f;
	private const int FontSize = 34;

	/// <summary>True to require the button to stay down.</summary>
	public bool Hold { get; init; }

	private bool _down;
	private float _held;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Stop;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		TextureFilter = TextureFilterEnum.LinearWithMipmaps;
		VisibilityChanged += () => { _down = false; _held = 0; };
	}

	private static bool French => GameOptions.Language == GameLanguage.French;
	private static bool Pad => Input.GetConnectedJoypads().Count > 0;

	private string Text => Hold
		? French ? "Maintiens pour passer" : "Hold to skip"
		: French ? "Appuie pour continuer" : "Press to continue";

	public override void _Input( InputEvent ev )
	{
		bool confirm = ev is InputEventKey { Echo: false, Keycode: Key.Enter or Key.KpEnter or Key.Space } ||
			ev is InputEventJoypadButton button && GameOptions.PadRemap( button.ButtonIndex ) == JoyButton.A;
		// The pad's back button becomes Escape, which would skip at once.
		bool back = ev is InputEventJoypadButton other && GameOptions.PadRemap( other.ButtonIndex ) == JoyButton.B;
		if ( !IsVisibleInTree() || GetTree().Paused || !(confirm || back) )
			return;
		if ( confirm )
			Set( ev.IsPressed() );
		GetViewport().SetInputAsHandled();
	}

	public override void _GuiInput( InputEvent ev )
	{
		if ( ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click )
			return;
		Set( click.Pressed );
		AcceptEvent();
	}

	private void Set( bool down )
	{
		if ( down && !_down && !Hold )
			EmitSignal( SignalName.Pressed );
		_down = down;
		if ( !down )
			_held = 0;
	}

	public override void _Process( double delta )
	{
		if ( !IsVisibleInTree() )
			return;
		var font = ThemeDB.FallbackFont;
		float width = font.GetStringSize( Text, HorizontalAlignment.Left, -1, FontSize ).X + Icon + 90 + (Pad ? 0 : 90);
		Size = new Vector2( width, Height );
		Position = GetViewportRect().Size - Size - Vector2.One * Margin;
		if ( _down && Hold && (_held += (float)delta) >= HoldSeconds )
		{
			_down = false;
			_held = 0;
			EmitSignal( SignalName.Pressed );
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		var font = ThemeDB.FallbackFont;
		var centre = new Vector2( Height / 2 + (Pad ? 0 : 45), Height / 2 );
		if ( Pad )
			DrawTextureRect( GD.Load<Texture2D>( GameOptions.PadIcon( "cross" ) ),
				new Rect2( centre - Vector2.One * Icon / 2, Vector2.One * Icon ), false );
		else
		{
			var cap = new StyleBoxFlat { BgColor = UiTheme.Color( "intro/cap_bg_color" ), BorderColor = Colors.White };
			cap.SetBorderWidthAll( 2 );
			cap.SetCornerRadiusAll( 10 );
			var key = new Rect2( centre - new Vector2( 62, 24 ), new Vector2( 124, 48 ) );
			DrawStyleBox( cap, key );
			DrawString( font, new Vector2( key.Position.X, centre.Y + 10 ), French ? "Entrée" : "Enter",
				HorizontalAlignment.Center, key.Size.X, 28, Colors.White );
		}

		if ( Hold )
		{
			float radius = Pad ? Icon / 2 + 8 : 72;
			DrawArc( centre, radius, 0, Mathf.Tau, 64, UiTheme.Color( "intro/draw_arc" ), 6, true );
			if ( _held > 0 )
				DrawArc( centre, radius, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * _held / HoldSeconds, 64,
					Colors.White, 6, true );
		}
		float text = centre.X + (Pad ? Icon / 2 : 70) + 24;
		DrawStringOutline( font, new Vector2( text, Height / 2 + FontSize * 0.36f ), Text, HorizontalAlignment.Left, -1, FontSize, 8, Colors.Black );
		DrawString( font, new Vector2( text, Height / 2 + FontSize * 0.36f ), Text, HorizontalAlignment.Left, -1, FontSize, Colors.White );
	}
}
