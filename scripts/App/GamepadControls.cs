using Godot;

/// <summary>
/// Plays the mouse-driven game with a pad: the left stick (or d-pad) moves a pointer, the
/// buttons click. The camera itself reads the right stick and triggers (ParkCamera).
///
///   A: left click (held, so drags work)   X: right click
///   B / Start: Escape                     LB / RB: turn the view by 90°
/// </summary>
public sealed partial class GamepadControls : CanvasLayer
{
	private const float DeadZone = 0.2f;
	private const float Speed = 1300f; // viewport pixels per second at full tilt

	private Polygon2D _arrow = null!;
	private Vector2 _position;
	private MouseButtonMask _held;

	public GamepadControls()
	{
		Name = "GamepadControls";
		Layer = 127;
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Ready()
	{
		Vector2[] shape = { new( 0, 0 ), new( 0, 34 ), new( 9, 26 ), new( 15, 40 ), new( 22, 37 ), new( 16, 24 ), new( 27, 23 ) };
		_arrow = new Polygon2D { Polygon = shape, Color = Colors.White, Visible = false };
		_arrow.AddChild( new Line2D { Points = shape, Closed = true, Width = 3f, DefaultColor = Colors.Black } );
		AddChild( _arrow );
		_position = GetViewport().GetVisibleRect().Size / 2f;
	}

	public override void _Process( double delta )
	{
		var move = Vector2.Zero;
		foreach ( int pad in Input.GetConnectedJoypads() )
		{
			var stick = new Vector2( Input.GetJoyAxis( pad, JoyAxis.LeftX ), Input.GetJoyAxis( pad, JoyAxis.LeftY ) );
			if ( stick.Length() > DeadZone )
				move += stick * stick.Length(); // fine near the centre, fast at full tilt
			if ( Input.IsJoyButtonPressed( pad, JoyButton.DpadLeft ) ) move.X -= 0.35f;
			if ( Input.IsJoyButtonPressed( pad, JoyButton.DpadRight ) ) move.X += 0.35f;
			if ( Input.IsJoyButtonPressed( pad, JoyButton.DpadUp ) ) move.Y -= 0.35f;
			if ( Input.IsJoyButtonPressed( pad, JoyButton.DpadDown ) ) move.Y += 0.35f;
		}
		if ( move == Vector2.Zero )
			return;

		// The game speed option scales delta; the pointer must not follow it.
		float seconds = (float)(delta / Mathf.Max( Engine.TimeScale, 0.01 ));
		var size = GetViewport().GetVisibleRect().Size;
		var before = _position;
		_position = (_position + move.LimitLength( 1f ) * Speed * seconds).Clamp( Vector2.Zero, size - Vector2.One );
		Show();
		var window = ToWindow( _position );
		Input.ParseInputEvent( new InputEventMouseMotion
		{
			Position = window,
			GlobalPosition = window,
			Relative = window - ToWindow( before ),
			ButtonMask = _held,
		} );
	}

	// Handled here, so the interface does not also take A as "accept".
	public override void _Input( InputEvent ev )
	{
		// A finger or a real mouse takes over: hide the drawn pointer.
		if ( ev is InputEventScreenTouch )
			_arrow.Visible = false;
		if ( ev is not InputEventJoypadButton button )
			return;

		switch ( button.ButtonIndex )
		{
			case JoyButton.A: Click( MouseButton.Left, MouseButtonMask.Left, button.Pressed ); break;
			case JoyButton.X: Click( MouseButton.Right, MouseButtonMask.Right, button.Pressed ); break;
			case JoyButton.B:
			case JoyButton.Start: Press( Key.Escape, button.Pressed ); break;
			case JoyButton.LeftShoulder: Press( Key.Left, button.Pressed ); break;
			case JoyButton.RightShoulder: Press( Key.Right, button.Pressed ); break;
		}
		GetViewport().SetInputAsHandled();
	}

	private new void Show()
	{
		_arrow.Position = _position;
		_arrow.Visible = true;
	}

	private void Click( MouseButton button, MouseButtonMask mask, bool pressed )
	{
		Show();
		if ( pressed ) _held |= mask;
		else _held &= ~mask;
		var window = ToWindow( _position );
		// Move first: buttons only react to a click on the control under the pointer.
		Input.ParseInputEvent( new InputEventMouseMotion { Position = window, GlobalPosition = window, ButtonMask = _held & ~mask } );
		Input.ParseInputEvent( new InputEventMouseButton
		{
			ButtonIndex = button, Pressed = pressed, Position = window, GlobalPosition = window, ButtonMask = _held,
		} );
	}

	public static void Press( Key key, bool pressed )
		=> Input.ParseInputEvent( new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed } );

	// Parsed events are in window pixels, before the 1920×1080 stretch.
	private Vector2 ToWindow( Vector2 viewport ) => GetViewport().GetFinalTransform() * viewport;
}
