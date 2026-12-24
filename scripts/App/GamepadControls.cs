using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Plays the mouse-driven game with a pad. There is no pointer to steer:
///
///   In a park: the d-pad (or left stick) moves the square one tile, the view following.
///   In menus, windows and the park's buttons (Y): the d-pad jumps from button to button.
///
///   Cross: click   Square: right click   Circle / Start: Escape   Triangle: park / buttons
///   Select: debug menu (Godot names them A, X, B, Y)
///   LB / RB: turn the view (or change tab in a window)
///
/// Both work by placing the unseen mouse pointer and clicking there, so every screen the
/// mouse can use works unchanged. The camera reads the right stick and triggers itself.
/// </summary>
public sealed partial class GamepadControls : CanvasLayer
{
	private const float RepeatDelay = 0.3f, RepeatEvery = 0.11f;

	/// <summary>True while the pad drives the park's square.</summary>
	public static bool GridActive { get; private set; }

	private readonly PadOverlay _overlay = new();
	private bool _padInUse, _buttonMode;
	private Control? _focused;
	private Vector2I _heldDirection;
	private float _repeat;
	private Vector2? _tileOffset;
	private (int Windows, bool Paused) _screen;

	public GamepadControls()
	{
		Name = "GamepadControls";
		Layer = 127;
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Ready() => AddChild( _overlay );

	private LevelLoader? Loader => GetParent().GetNodeOrNull<LevelLoader>( "LevelLoader" );
	private ParkCamera? Camera => GetParent().GetNodeOrNull<ParkCamera>( "Camera" );

	// A park seen by its own camera with nothing open over it.
	private bool InPark()
		=> Loader is { CurrentLevel: not ("" or "menu" or "lobby" or "wIntro") }
			&& Camera is { Current: true, IsFreeCam: false }
			&& !UiWindowStack.HasAny && !GetTree().Paused
			&& GetTree().Root.FindChild( "DebugPanel", true, false ) is not Control { Visible: true };

	// First person: the camcorder reads the pad itself (walk and look).
	private bool Walking => !GetTree().Paused && GetViewport().GetCamera3D() is CamcorderCamera { IsActive: true };

	public override void _Process( double delta )
	{
		bool walking = Walking;
		bool park = InPark();
		bool grid = _padInUse && park && !_buttonMode;
		if ( grid != GridActive )
		{
			GridActive = grid;
			_tileOffset = null;
			if ( grid )
				MoveMouse( Centre );
		}

		// A window opened or closed: what was framed may now be covered.
		var screen = (UiWindowStack.Count, GetTree().Paused);
		if ( screen != _screen )
		{
			_screen = screen;
			_focused = null;
		}

		if ( _focused != null && (!IsInstanceValid( _focused ) || !_focused.IsVisibleInTree() || grid) )
			_focused = null;
		_overlay.Frame = _padInUse && !grid && _focused != null
			? _focused.GetGlobalTransformWithCanvas() * new Rect2( Vector2.Zero, _focused.Size ) : null;
		_overlay.Hints = !_padInUse ? null : walking ? Hints.Walk : grid ? Hints.Grid : park ? Hints.ParkButtons : Hints.Menu;
		_overlay.QueueRedraw();

		var direction = walking ? Vector2I.Zero : Direction();
		if ( direction == Vector2I.Zero )
		{
			_heldDirection = direction;
			return;
		}
		// The game speed option scales delta; the repeat rate must not follow it.
		_repeat -= (float)(delta / Mathf.Max( Engine.TimeScale, 0.01 ));
		if ( direction != _heldDirection )
			_repeat = RepeatDelay;
		else if ( _repeat > 0 )
			return;
		else
			_repeat = RepeatEvery;
		_heldDirection = direction;
		_padInUse = true;

		if ( GridActive )
			StepSquare( direction );
		else
			JumpToButton( direction );
	}

	// Device 0 even when none is listed: injected events (tests) have no device entry.
	public static IEnumerable<int> Pads => Input.GetConnectedJoypads().DefaultIfEmpty( 0 );

	private static Vector2I Direction()
	{
		foreach ( int pad in Pads )
		{
			int x = (Input.IsJoyButtonPressed( pad, JoyButton.DpadRight ) ? 1 : 0) - (Input.IsJoyButtonPressed( pad, JoyButton.DpadLeft ) ? 1 : 0);
			int y = (Input.IsJoyButtonPressed( pad, JoyButton.DpadDown ) ? 1 : 0) - (Input.IsJoyButtonPressed( pad, JoyButton.DpadUp ) ? 1 : 0);
			if ( x != 0 ) return new Vector2I( x, 0 );
			if ( y != 0 ) return new Vector2I( 0, y );

			var stick = new Vector2( Input.GetJoyAxis( pad, JoyAxis.LeftX ), Input.GetJoyAxis( pad, JoyAxis.LeftY ) );
			if ( stick.Length() > 0.5f )
				return Mathf.Abs( stick.X ) > Mathf.Abs( stick.Y )
					? new Vector2I( Mathf.Sign( stick.X ), 0 ) : new Vector2I( 0, Mathf.Sign( stick.Y ) );
		}
		return Vector2I.Zero;
	}

	// ── Park square ───────────────────────────────────────────────────────────

	private Vector2 Centre => GetViewport().GetVisibleRect().Size / 2f;

	private void StepSquare( Vector2I direction )
	{
		if ( Camera is not { } camera || Loader is not { } loader )
			return;
		// Where tile centres fall, read once from the tile under the middle of the screen.
		if ( _tileOffset == null && loader.TerrainRuntime.TryProjectMouseToTerrainTileWorld( camera, Centre, out _, out var tile ) )
			_tileOffset = new Vector2( tile.X, tile.Z );
		camera.StepTile( direction, TileGrid.TileWorldSize, _tileOffset ?? Vector2.Zero );
		MoveMouse( Centre );
	}

	// ── Button to button ──────────────────────────────────────────────────────

	private void JumpToButton( Vector2I direction )
	{
		// Sideways on a slider moves its value.
		if ( _focused is Godot.Range slider && direction.X != 0 )
		{
			slider.Value += direction.X * Mathf.Max( slider.Step, (slider.MaxValue - slider.MinValue) / 20 );
			return;
		}

		var targets = Targets();
		if ( targets.Count == 0 )
			return;

		Control? best = null;
		if ( _focused == null || !targets.Any( t => t.Control == _focused ) )
		{
			// In a park, start in the middle of the bottom bar; elsewhere at the top.
			var screen = GetViewport().GetVisibleRect().Size;
			var bottom = new Vector2( screen.X * 0.4f, screen.Y );
			best = (InPark() ? targets.OrderBy( t => t.Rect.GetCenter().DistanceSquaredTo( bottom ) )
				: targets.OrderBy( t => t.Rect.Position.Y ).ThenBy( t => t.Rect.Position.X )).First().Control;
		}
		else
		{
			var from = targets.First( t => t.Control == _focused ).Rect.GetCenter();
			float score = float.MaxValue;
			foreach ( var (control, rect) in targets )
			{
				var offset = rect.GetCenter() - from;
				float along = offset.Dot( direction ), across = Mathf.Abs( offset.Dot( new Vector2( direction.Y, direction.X ) ) );
				if ( control == _focused || along <= 4f || along + across * 2.5f >= score )
					continue;
				score = along + across * 2.5f;
				best = control;
			}
		}
		if ( best != null )
			Focus( best );
	}

	private void Focus( Control control )
	{
		for ( var parent = control.GetParent(); parent != null; parent = parent.GetParent() )
			if ( parent is ScrollContainer scroll )
				scroll.EnsureControlVisible( control );
		_focused = control;
		Callable.From( () =>
		{
			if ( IsInstanceValid( control ) )
				MoveMouse( control.GetGlobalTransformWithCanvas() * (control.Size / 2f) );
		} ).CallDeferred();
	}

	// Clickable controls that no window or panel drawn later covers.
	private List<(Control Control, Rect2 Rect)> Targets()
	{
		var drawn = new List<(int Layer, int Order, Control Control, Rect2 Rect)>();
		void Walk( Node node, int layer )
		{
			if ( node == this || node is Window && node != GetTree().Root ) return;
			if ( node is CanvasLayer canvas )
			{
				if ( !canvas.Visible ) return;
				layer = canvas.Layer;
			}
			if ( node is CanvasItem { Visible: false } ) return;
			if ( node is Control control && control.MouseFilter == Control.MouseFilterEnum.Stop )
				drawn.Add( (layer, drawn.Count, control, control.GetGlobalTransformWithCanvas() * new Rect2( Vector2.Zero, control.Size )) );
			foreach ( var child in node.GetChildren() )
				Walk( child, layer );
		}
		Walk( GetTree().Root, 0 );
		drawn.Sort( ( a, b ) => a.Layer != b.Layer ? a.Layer.CompareTo( b.Layer ) : a.Order.CompareTo( b.Order ) );

		var screen = GetViewport().GetVisibleRect();
		var targets = new List<(Control, Rect2)>();
		for ( int i = 0; i < drawn.Count; i++ )
		{
			var (_, _, control, rect) = drawn[i];
			if ( control is not (BaseButton { Disabled: false } or LineEdit or Godot.Range { MouseFilter: Control.MouseFilterEnum.Stop } or ItemList or Tree) )
				continue;
			bool scrolled = false;
			for ( var parent = control.GetParent(); parent != null; parent = parent.GetParent() )
				scrolled |= parent is ScrollContainer;
			var centre = rect.GetCenter();
			if ( !scrolled && (!screen.HasPoint( centre ) || drawn.Skip( i + 1 ).Any( over =>
				over.Rect.HasPoint( centre ) && !control.IsAncestorOf( over.Control ) )) )
				continue;
			targets.Add( (control, rect) );
		}
		return targets;
	}

	private void ChangeTab( int step )
	{
		var tabs = GetTree().Root.FindChildren( "*", "TabContainer", true, false )
			.OfType<TabContainer>().FirstOrDefault( t => t.IsVisibleInTree() );
		if ( tabs != null )
			tabs.CurrentTab = Mathf.PosMod( tabs.CurrentTab + step, tabs.GetTabCount() );
	}

	// ── Buttons ───────────────────────────────────────────────────────────────

	// Handled here, so the interface does not also take A as "accept".
	public override void _Input( InputEvent ev )
	{
		// A finger takes over: no frame nor hints.
		if ( ev is InputEventScreenTouch )
			_padInUse = false;
		if ( ev is not InputEventJoypadButton button )
			return;
		_padInUse = true;

		// So has the title screen.
		if ( button.Pressed && Loader?.GetNodeOrNull<MainMenu>( "MainMenu" ) is { } menu && menu.PadShortcut( button.ButtonIndex ) )
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		// The settings window has its own shortcuts, written on its buttons.
		if ( GetTree().Root.FindChildren( "*", "Control", true, false ).OfType<OptionsMenuDialog>()
			.FirstOrDefault( d => d.IsVisibleInTree() ) is { } options && button.Pressed )
		{
			switch ( button.ButtonIndex )
			{
				case JoyButton.LeftShoulder: options.NextTab( -1 ); GetViewport().SetInputAsHandled(); return;
				case JoyButton.RightShoulder: options.NextTab( 1 ); GetViewport().SetInputAsHandled(); return;
				case JoyButton.X: options.PadApply(); GetViewport().SetInputAsHandled(); return;
				case JoyButton.Y: options.PadDefaults(); GetViewport().SetInputAsHandled(); return;
			}
		}

		switch ( button.ButtonIndex )
		{
			case JoyButton.A: Click( MouseButton.Left, button.Pressed ); break;
			case JoyButton.X: Click( MouseButton.Right, button.Pressed ); break;
			case JoyButton.B:
			case JoyButton.Start: Press( Key.Escape, button.Pressed ); break;
			case JoyButton.Back: Press( Key.F1, button.Pressed ); break;
			case JoyButton.Y when button.Pressed && InPark():
				_buttonMode = !_buttonMode;
				_focused = null;
				if ( _buttonMode )
					JumpToButton( Vector2I.Zero ); // show the frame at once
				break;
			case JoyButton.LeftShoulder or JoyButton.RightShoulder:
				int step = button.ButtonIndex == JoyButton.LeftShoulder ? -1 : 1;
				if ( Walking ) break;
				if ( InPark() ) Press( step < 0 ? Key.Left : Key.Right, button.Pressed );
				else if ( button.Pressed ) ChangeTab( step );
				break;
		}
		GetViewport().SetInputAsHandled();
	}

	private void Click( MouseButton button, bool pressed )
	{
		// Outside the park square, a click goes to the framed button.
		var at = GridActive ? Centre
			: _focused != null && IsInstanceValid( _focused ) ? _focused.GetGlobalTransformWithCanvas() * (_focused.Size / 2f)
			: GetViewport().GetMousePosition();
		MoveMouse( at );
		var window = ToWindow( at );
		var mask = button == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right;
		Input.ParseInputEvent( new InputEventMouseButton
		{
			ButtonIndex = button, Pressed = pressed, Position = window, GlobalPosition = window, ButtonMask = pressed ? mask : 0,
		} );
	}

	private void MoveMouse( Vector2 viewport )
	{
		var window = ToWindow( viewport );
		Input.ParseInputEvent( new InputEventMouseMotion { Position = window, GlobalPosition = window } );
	}

	public static void Press( Key key, bool pressed )
		=> Input.ParseInputEvent( new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed } );

	// Parsed events are in window pixels, before the 1920×1080 stretch.
	private Vector2 ToWindow( Vector2 viewport ) => GetViewport().GetFinalTransform() * viewport;

	// ── Frame and button hints ────────────────────────────────────────────────

	private enum Hints { Grid, ParkButtons, Menu, Walk }


	private sealed partial class PadOverlay : Control
	{
		public Rect2? Frame;
		public Hints? Hints;

		public override void _Ready()
		{
			SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
			MouseFilter = MouseFilterEnum.Ignore;
			TextureFilter = TextureFilterEnum.LinearWithMipmaps;
		}

		private static bool French => GameOptions.Language == GameLanguage.French;
		private static string T( string english, string french ) => French ? french : english;

		public override void _Draw()
		{
			if ( Frame is { } frame )
			{
				DrawRect( frame.Grow( 6 ), Colors.Black, false, 10 );
				DrawRect( frame.Grow( 6 ), new Color( "ffd83d" ), false, 5 );
			}
			if ( Hints is not { } hints )
				return;

			// Each entry: the pictures of content/input to show, then what they do.
			(string[] Icons, string Label)[] items = hints switch
			{
				GamepadControls.Hints.Grid => new[]
				{
					(One( "dpad" ), T( "Move", "Déplacer" )), (One( "cross" ), T( "Place", "Poser" )), (One( "circle" ), T( "Cancel", "Annuler" )),
					(One( "square" ), T( "Object", "Objet" )), (One( "triangle" ), T( "Buttons", "Boutons" )), (One( "share" ), "Debug"),
				},
				GamepadControls.Hints.Walk => new[]
				{
					(One( "dpad" ), T( "Walk", "Marcher" )), (One( "r" ), T( "Look", "Regarder" )), (One( "circle" ), T( "Leave", "Sortir" )),
				},
				GamepadControls.Hints.ParkButtons => new[]
				{
					(One( "dpad" ), T( "Choose", "Choisir" )), (One( "cross" ), T( "Confirm", "Valider" )),
					(One( "triangle" ), T( "Back to the park", "Retour au parc" )), (One( "share" ), "Debug"),
				},
				_ => new[]
				{
					(One( "dpad" ), T( "Choose", "Choisir" )), (One( "cross" ), T( "Confirm", "Valider" )), (One( "circle" ), T( "Back", "Retour" )),
					(new[] { "l1", "r1" }, T( "Tabs", "Onglets" )), (One( "share" ), "Debug"),
				},
			};

			var font = ThemeDB.FallbackFont;
			const int size = 24;
			const float icon = 46, gap = 8, between = 26;
			float Width( (string[] Icons, string Label) item )
				=> item.Icons.Length * icon + gap + font.GetStringSize( item.Label, HorizontalAlignment.Left, -1, size ).X + between;

			// The debug panel takes the right side of the screen.
			float area = GetTree().Root.FindChild( "DebugPanel", true, false ) is Control { Visible: true } debug
				? debug.GetGlobalRect().Position.X : Size.X;
			float total = items.Sum( i => Width( i ) ), x = Mathf.Max( 20, (area - total) / 2f ), y = 34;
			DrawRect( new Rect2( x - 16, y - 28, total + 6, 56 ), new Color( 0, 0, 0, 0.6f ) );
			foreach ( var item in items )
			{
				float end = x + Width( item );
				foreach ( var name in item.Icons )
				{
					DrawTextureRect( Picture( name ), new Rect2( x, y - icon / 2f, icon, icon ), false );
					x += icon;
				}
				DrawString( font, new Vector2( x + gap, y + 8 ), item.Label, HorizontalAlignment.Left, -1, size, Colors.White );
				x = end;
			}
		}

		private static string[] One( string name ) => new[] { name };

		// PlayStation prompts by JulioCacko (CC0): content/input/LICENSE.txt.
		private readonly Dictionary<string, Texture2D> _pictures = new();

		private Texture2D Picture( string name )
			=> _pictures.TryGetValue( name, out var picture ) ? picture
				: _pictures[name] = GD.Load<Texture2D>( $"res://content/input/ps_{name}.png" );
	}
}
