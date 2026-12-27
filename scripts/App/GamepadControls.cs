using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Plays the mouse-driven game with a pad. There is no pointer to steer:
///
///   In a park: the d-pad steps by tile. The left stick pans quickly.
///   In menus, windows and the park's buttons (Triangle): the d-pad jumps from button to button.
///
///   Cross: click   Triangle: toolbar / hold for actions   Circle: cancel   Start: pause   Square: copy
///   Select: park map   L3 + R3: debug menu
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
	private readonly ParkActionWheel _wheel = new();
	private PadWindow _marks = new();
	// Null for the windows that bind their own buttons.
	private Control? Window => Mission == null && Catalogue == null && Options == null ? PadWindow.Open( GetTree() ) : null;
	private static bool _padInUse;
	/// <summary>Whether the pad was used last, rather than the mouse, the keyboard or a finger.</summary>
	public static bool PadInUse => _padInUse;
	private bool _buttonMode;
	private const float HoldTime = 0.35f;
	private float _triangleTime;
	private int? _triangleDevice;
	private Vector2? _rightPress;
	private float _circleTime;
	private int? _circleDevice; // Circle held on an object being placed.
	private IncMissionDialog? Mission => GetTree().GetNodesInGroup( "mission_dialog" )
		.OfType<IncMissionDialog>().FirstOrDefault( d => d.IsVisibleInTree() );
	private IncUi? ParkUi => GetTree().GetFirstNodeInGroup( "park_inc_ui" ) as IncUi;
	private OptionsMenuDialog? Options => GetTree().GetNodesInGroup( "options_dialog" )
		.OfType<OptionsMenuDialog>().FirstOrDefault( d => d.IsVisibleInTree() );
	private IncAttractDialog? Catalogue => !GetTree().Paused ? ParkUi?.Build.ActiveCatalogue : null;

	private void UpdateTriangle( double delta, bool park )
	{
		if ( _triangleDevice is not {} device ) return;
		if ( !park ) { _triangleDevice = null; return; }
		_triangleTime += (float)(delta / Mathf.Max( Engine.TimeScale, 0.01 ));
		if ( _triangleTime < HoldTime || _buttonMode ) return;
		_triangleDevice = null;
		var target = ObjectInteractor.Pick( GetTree(), Centre, obj => obj.IsVisibleInTree() );
		if ( target == null && Camera is {} camera && Loader?.TerrainRuntime is ParkTerrainRuntime terrain &&
			terrain.TryProjectMouseToTerrainTileWorld( camera, Centre, out var tile, out _ ) &&
			terrain.PlacedAt( tile ) is {} root )
			target = root.GetChildren().OfType<ObjectInteractor>().FirstOrDefault();
		if ( target != null ) _wheel.Open( target, device );
		if ( !_wheel.Visible && GetTree().GetFirstNodeInGroup( "park_tool_palette" ) is IncToolPalette tools )
			_wheel.OpenTools( tools, device );
	}
	// A tap of Circle turns the object being placed, holding it cancels.
	private void UpdateCircle( double delta, bool park )
	{
		if ( _circleDevice == null ) return;
		if ( !park || ParkUi?.Cursor is not { Placing: true } cursor ) { _circleDevice = null; return; }
		_circleTime += (float)(delta / Mathf.Max( Engine.TimeScale, 0.01 ));
		if ( _circleTime < HoldTime ) return;
		_circleDevice = null;
		cursor.CancelPadTool();
	}

	private readonly Dictionary<int, int> _stickClicks = new();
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

	public override void _Ready()
	{
		AddChild( _overlay );
		AddChild( _wheel );
		PadWindow.Watch( GetTree() );
	}

	private LevelLoader? Loader => GetParent().GetNodeOrNull<LevelLoader>( "LevelLoader" );
	private ParkCamera? Camera => GetParent().GetNodeOrNull<ParkCamera>( "Camera" );

	// A park seen by its own camera with nothing open over it.
	private bool InPark()
		=> Loader is { CurrentLevel: not ("" or "menu" or "lobby" or "wIntro") }
			&& Camera is { Current: true, IsFreeCam: false }
			&& !UiWindowStack.BlocksCamera && !GetTree().Paused
			&& GetTree().Root.FindChild( "DebugPanel", true, false ) is not Control { Visible: true };

	// First person: the camcorder reads the pad itself (walk and look).
	private bool Walking => !GetTree().Paused && GetViewport().GetCamera3D() is CamcorderCamera { IsActive: true };

	public override void _Process( double delta )
	{
		if ( GetTree().GetFirstNodeInGroup( "park_tool_palette" ) is IncToolPalette tools )
			tools.Visible = !_padInUse || SecondScreen.Instance?.Shows( tools ) == true;
		_overlay.Visible = !_wheel.Visible;
		if ( _wheel.Visible ) return;
		bool walking = Walking;
		bool park = InPark();
		UpdateTriangle( delta, park );
		UpdateCircle( delta, park );
		if ( _wheel.Visible ) return;
		// Only Triangle enters the toolbar. Returning from a catalogue, a
		// staff window or a popup always restores the placement cursor.
		if ( !park ) _buttonMode = false;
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

		if ( _focused != null && (!IsInstanceValid( _focused ) || !_focused.IsVisibleInTree() || grid || _focused is BaseButton { Disabled: true }) )
			_focused = null;
		var catalogue = Catalogue;
		var window = Window;
		// A window that was freed took the marks with it.
		if ( !IsInstanceValid( _marks ) ) _marks = new PadWindow();
		if ( window != null || _marks.GetParent() != null ) _marks.Follow( window, _padInUse, delta );
		bool bindings = Mission != null || window != null;
		if ( bindings ) _focused = null;
		if ( _padInUse && !bindings && !grid && !walking && _focused == null && catalogue == null &&
			(park || UiWindowStack.BlocksCamera || GetTree().Paused || Loader?.CurrentLevel == "menu") )
			JumpToButton( Vector2I.Zero );
		Rect2? frame = catalogue == null && _padInUse && !grid && _focused != null
			? _focused.GetGlobalTransformWithCanvas() * new Rect2( Vector2.Zero, _focused.Size ) : null;
		bool below = _focused != null && SecondScreen.Instance?.Shows( _focused ) == true;
		_overlay.Frame = below ? null : frame;
		SecondScreen.Instance?.Frame( below ? frame : null );
		_overlay.Hints = !_padInUse ? null : walking ? Hints.Walk : grid ? Hints.Grid : park ? Hints.ParkButtons : Hints.Menu;
		_overlay.Reticle = grid;
		_overlay.Plate = park;
		if ( grid && ParkUi?.Cursor is {} cursor )
			_overlay.Hints = cursor.DrawingPath ? (cursor.ExtendingPath ? Hints.Extend : Hints.Path) :
				cursor.Placing ? (cursor.Repeating ? Hints.Series : Hints.Place) : cursor.Selecting ? Hints.Grid : Hints.Tool;
		if ( _padInUse && catalogue != null ) _overlay.Hints = catalogue.Mystery ? Hints.Mystery : Hints.Catalogue;
		if ( _padInUse && park && ParkUi is {} ui )
			_overlay.BarPixels = ui.BarPixels;
		if ( _overlay.Hints == Hints.Menu && (Options != null || Loader?.CurrentLevel == "lobby") ) _overlay.Hints = null;
		_overlay.InHud = ParkUi != null && !GetTree().Paused && !walking;
		_overlay.QueueRedraw();

		var direction = walking ? Vector2I.Zero : Direction( allowStick: !GridActive );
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

		Navigate( direction );
	}

	private void Navigate( Vector2I direction )
	{
		if ( Window is { } open )
		{
			if ( !IsInstanceValid( _marks ) ) _marks = new PadWindow();
			_marks.Move( open, direction );
		}
		else if ( InPark() && !_buttonMode ) StepSquare( direction );
		else if ( Catalogue is {} catalog )
		{
			// Up and down pick a line; only the shoulder buttons change tab.
			if ( direction.Y != 0 ) catalog.PadMove( direction.Y );
		}
		else JumpToButton( direction );
	}

	// Device 0 even when none is listed: injected events (tests) have no device entry.
	public static IEnumerable<int> Pads => Input.GetConnectedJoypads().DefaultIfEmpty( 0 );

	private static Vector2I Direction( bool allowStick )
	{
		foreach ( int pad in Pads )
		{
			int x = (Input.IsJoyButtonPressed( pad, JoyButton.DpadRight ) ? 1 : 0) - (Input.IsJoyButtonPressed( pad, JoyButton.DpadLeft ) ? 1 : 0);
			int y = (Input.IsJoyButtonPressed( pad, JoyButton.DpadDown ) ? 1 : 0) - (Input.IsJoyButtonPressed( pad, JoyButton.DpadUp ) ? 1 : 0);
			if ( x != 0 ) return new Vector2I( x, 0 );
			if ( y != 0 ) return new Vector2I( 0, y );

			if ( !allowStick ) continue;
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
		if ( direction.Y != 0 && _focused is Tree tree && tree.GetRoot() is {} root && root.GetChildCount() > 0 )
		{
			int row = (tree.GetSelected()?.GetIndex() ?? -1) + direction.Y;
			if ( row >= 0 && row < root.GetChildCount() )
			{
				var item = root.GetChild( row );
				tree.SetSelected( item, 0 );
				tree.ScrollToItem( item );
				return;
			}
		}
		if ( direction.Y != 0 && _focused is ItemList list && list.ItemCount > 0 )
		{
			int row = list.GetSelectedItems().FirstOrDefault( -1 ) + direction.Y;
			if ( row >= 0 && row < list.ItemCount )
			{
				list.Select( row );
				list.EnsureCurrentIsVisible();
				list.EmitSignal( ItemList.SignalName.ItemSelected, row );
				return;
			}
		}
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
			// Start at Attractions in the toolbar and the first playable tile on the title screen.
			var screen = GetViewport().GetVisibleRect().Size;
			var bottom = new Vector2( screen.X * 0.4f, screen.Y );
			best = (InPark() ? targets.OrderBy( t => t.Control.Name == "giz_attract" ? 0 : 1 ).ThenBy( t => t.Rect.GetCenter().DistanceSquaredTo( bottom ) )
				: targets.OrderBy( t => t.Control.Name == "tile0" ? 0 : 1 )
					.ThenBy( t => t.Rect.Position.Y ).ThenBy( t => t.Rect.Position.X )).First().Control;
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
			if ( _focused == control && IsInstanceValid( control ) && control.IsVisibleInTree() && !control.IsQueuedForDeletion() &&
				SecondScreen.Instance?.Shows( control ) != true )
				MoveMouse( control.GetGlobalTransformWithCanvas() * (control.Size / 2f) );
		} ).CallDeferred();
	}

	// Past any window or veil of the main screen, so the two screens never cover each other.
	private const float BelowOffset = 2000;

	// Clickable controls that no window or panel drawn later covers.
	private List<(Control Control, Rect2 Rect)> Targets()
	{
		var drawn = new List<(int Layer, int Order, Control Control, Rect2 Rect)>();
		bool includeHud = _buttonMode && InPark();
		void Walk( Node node, int layer )
		{
			if ( !includeHud && node is IncHudOverlay ) return;
			if ( node == this || node.IsQueuedForDeletion() || node is Window && node != GetTree().Root ) return;
			if ( node is CanvasLayer canvas )
			{
				if ( !canvas.Visible ) return;
				layer = canvas.Layer;
			}
			if ( node is CanvasItem { Visible: false } ) return;
			if ( node is Control control && control.MouseFilter == Control.MouseFilterEnum.Stop )
			{
				var area = control.GetGlobalTransformWithCanvas() * new Rect2( Vector2.Zero, control.Size );
				if ( SecondScreen.Instance?.Shows( control ) == true )
				{
					// A screen nobody sees offers nothing.
					if ( SecondScreen.Instance.Active )
						drawn.Add( (layer, drawn.Count, control, new Rect2( area.Position + Vector2.Down * BelowOffset, area.Size )) );
				}
				else
					drawn.Add( (layer, drawn.Count, control, area) );
			}
			foreach ( var child in node.GetChildren() )
				Walk( child, layer );
		}
		// Scrollable rows behind a modal sheet must never be selectable through it.
		if ( Options is {} options ) Walk( options, 0 );
		else Walk( GetTree().Root, 0 );
		drawn.Sort( ( a, b ) => a.Layer != b.Layer ? a.Layer.CompareTo( b.Layer ) : a.Order.CompareTo( b.Order ) );

		var screen = GetViewport().GetVisibleRect();
		if ( SecondScreen.Instance is { Active: true } lower )
			screen = screen.Merge( new Rect2( 0, BelowOffset, lower.Viewport.Size.X, lower.Viewport.Size.Y ) );
		var targets = new List<(Control, Rect2)>();
		for ( int i = 0; i < drawn.Count; i++ )
		{
			var (_, _, control, rect) = drawn[i];
			if ( control is not (BaseButton { Disabled: false } or IncMd2Button { Disabled: false } or LineEdit or Godot.Range { MouseFilter: Control.MouseFilterEnum.Stop } or ItemList or Tree) )
				continue;
			if ( !includeHud && control.IsInGroup( "park_toolbar" ) ) continue;
			bool scrolled = false;
			for ( var parent = control.GetParent(); parent != null; parent = parent.GetParent() )
				scrolled |= parent is ScrollContainer;
			var centre = rect.GetCenter();
			if ( (!scrolled && !screen.HasPoint( centre )) || drawn.Skip( i + 1 ).Any( over =>
				over.Rect.HasPoint( centre ) && !control.IsAncestorOf( over.Control ) && (!scrolled || over.Rect.Encloses( screen )) ) )
				continue;
			targets.Add( (control, rect) );
		}
		// An open category menu or window keeps the pad until it is cancelled.
		var menu = GetTree().GetFirstNodeInGroup( "park_toolbar_popup" ) as Control;
		var held = menu?.IsVisibleInTree() == true
			? targets.Where( t => menu.IsAncestorOf( t.Item1 ) ).ToList()
			: targets.Where( t => SecondScreen.Instance?.InWindow( t.Item1 ) == true ).ToList();
		return held.Count > 0 ? held : targets;
	}

	private void ChangeTab( int step )
	{
		var tabs = GetTree().Root.FindChildren( "*", "TabContainer", true, false )
			.OfType<TabContainer>().FirstOrDefault( t => t.IsVisibleInTree() );
		if ( tabs != null && tabs.GetTabCount() > 0 )
			tabs.CurrentTab = Mathf.PosMod( tabs.CurrentTab + step, tabs.GetTabCount() );
	}

	// ── Buttons ───────────────────────────────────────────────────────────────

	// Handled here, so the interface does not also take A as "accept".
	public override void _UnhandledInput( InputEvent ev )
	{
		if ( ev is InputEventMouseMotion motion && _rightPress is {} origin &&
			origin.DistanceTo( motion.Position ) > 14 ) _rightPress = null;
		if ( ev is not InputEventMouseButton { ButtonIndex: MouseButton.Right } mouse ) return;
		var start = _rightPress;
		_rightPress = null;
		if ( !InPark() || _wheel.Visible || GetTree().GetFirstNodeInGroup( "park_tool_palette" ) is not IncToolPalette tools ) return;
		if ( mouse.Pressed ) _rightPress = mouse.Position;
		else if ( start is {} at && at.DistanceTo( mouse.Position ) <= 14 )
		{
			_wheel.OpenTools( tools, -1, mouse.Position );
			GetViewport().SetInputAsHandled();
		}
	}

	internal void OpenMouseWheel( ObjectInteractor target, Vector2 position ) => _wheel.Open( target, -1, position );

	public override void _Input( InputEvent ev )
	{
		// Rewritten in place, so that every later reader sees the same button.
		if ( ev is InputEventJoypadButton raw )
			raw.ButtonIndex = GameOptions.PadRemap( raw.ButtonIndex );
		// The objectives window binds its own buttons: nothing is pointed at there.
		if ( ev is InputEventJoypadButton bound && bound.ButtonIndex is not (JoyButton.LeftStick or JoyButton.Start) &&
			Mission is { } mission && !GetTree().Paused )
		{
			_padInUse = true;
			if ( bound.Pressed )
				mission.Pad( bound.ButtonIndex );
			GetViewport().SetInputAsHandled();
			return;
		}
		if ( ev is InputEventJoypadButton { ButtonIndex: JoyButton.LeftStick or JoyButton.RightStick } click )
		{
			int bit = click.ButtonIndex == JoyButton.LeftStick ? 1 : 2;
			int previous = _stickClicks.GetValueOrDefault( click.Device );
			int current = click.Pressed ? previous | bit : previous & ~bit;
			_stickClicks[click.Device] = current;
			if ( current == 3 && previous != 3 && !_wheel.Visible && !UiWindowStack.HasAny && !GetTree().Paused )
			{
				Press( Key.F1, true );
				Press( Key.F1, false );
			}
			GetViewport().SetInputAsHandled();
			return;
		}
		if ( _wheel.Visible )
		{
			_wheel.Handle( ev );
			GetViewport().SetInputAsHandled();
			return;
		}
		// A finger takes over: no frame nor hints.
		if ( ev is InputEventScreenTouch or InputEventKey or InputEventMouseButton { Device: >= 0 } || ev is InputEventMouseMotion { Device: >= 0, Relative: var offset } && offset != Vector2.Zero )
			_padInUse = false;
		if ( ev is InputEventJoypadMotion axis && Mathf.Abs( axis.AxisValue ) > 0.25f )
			_padInUse = true;
		if ( ev is not InputEventJoypadButton button )
			return;
		_padInUse = true;

		// A tap can begin and end between frames. Handle its first step here,
		// leaving the held-button repeat to _Process.
		if ( !Walking && button.ButtonIndex is JoyButton.DpadLeft or JoyButton.DpadRight or JoyButton.DpadUp or JoyButton.DpadDown )
		{
			if ( button.Pressed )
			{
				_heldDirection = button.ButtonIndex switch
				{
					JoyButton.DpadLeft => Vector2I.Left, JoyButton.DpadRight => Vector2I.Right,
					JoyButton.DpadUp => Vector2I.Up, _ => Vector2I.Down,
				};
				_repeat = RepeatDelay;
				Navigate( _heldDirection );
			}
			else _heldDirection = Vector2I.Zero;
			GetViewport().SetInputAsHandled();
			return;
		}

		// So has the title screen.
		if ( button.Pressed && Loader?.GetNodeOrNull<MainMenu>( "MainMenu" ) is { } menu && menu.PadShortcut( button.ButtonIndex ) )
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		// The settings window has its own shortcuts, written on its buttons.
		if ( button.Pressed && Options is {} options )
		{
			switch ( button.ButtonIndex )
			{
				case JoyButton.LeftShoulder: options.NextTab( -1 ); GetViewport().SetInputAsHandled(); return;
				case JoyButton.RightShoulder: options.NextTab( 1 ); GetViewport().SetInputAsHandled(); return;
				case JoyButton.X: options.PadApply(); GetViewport().SetInputAsHandled(); return;
				case JoyButton.Y: options.PadDefaults(); GetViewport().SetInputAsHandled(); return;
			}
		}

		// The island screen: shoulders change island, confirm enters, back asks to leave.
		if ( !GetTree().Paused && !UiWindowStack.HasAny &&
			Loader?.GetNodeOrNull<LobbyController>( "LobbyController" ) is { } lobby &&
			button.ButtonIndex is JoyButton.LeftShoulder or JoyButton.RightShoulder or JoyButton.A or JoyButton.B )
		{
			if ( button.Pressed )
				switch ( button.ButtonIndex )
				{
					case JoyButton.LeftShoulder: lobby.Step( -1 ); break;
					case JoyButton.RightShoulder: lobby.Step( 1 ); break;
					case JoyButton.A: lobby.Enter(); break;
					default: lobby.Cancel(); break;
				}
			GetViewport().SetInputAsHandled();
			return;
		}

		if ( Window is { } open && button.ButtonIndex is not (JoyButton.B or JoyButton.Start or JoyButton.Back) )
		{
			if ( !IsInstanceValid( _marks ) ) _marks = new PadWindow();
			if ( !button.Pressed || _marks.Button( open, button.ButtonIndex ) )
			{
				GetViewport().SetInputAsHandled();
				return;
			}
		}

		switch ( button.ButtonIndex )
		{
			case JoyButton.A when !_buttonMode && InPark() && ParkUi?.Cursor is { DrawingPath: true } path:
				if ( button.Pressed ) path.PlacePadPath();
				break;
			case JoyButton.A when Catalogue is {} catalogue:
				if ( button.Pressed ) catalogue.PadChoose();
				break;
			case JoyButton.A when _focused is Tree tree:
				if ( button.Pressed ) tree.EmitSignal( Tree.SignalName.ItemActivated );
				break;
			case JoyButton.A when _focused is ItemList list:
				if ( button.Pressed && list.GetSelectedItems() is [var index, ..] )
					list.EmitSignal( ItemList.SignalName.ItemActivated, index );
				break;
			case JoyButton.A: Click( MouseButton.Left, button.Pressed ); break;
			case JoyButton.X when button.Pressed && InPark() && !_buttonMode:
				ParkUi?.Cursor.CopyOrRepeat( Centre );
				break;
			case JoyButton.B when button.Pressed && InPark() && !_buttonMode && ParkUi?.Cursor is { Placing: true }:
				_circleTime = 0;
				_circleDevice = button.Device;
				break;
			case JoyButton.B when !button.Pressed && _circleDevice == button.Device:
				_circleDevice = null;
				if ( InPark() ) ParkUi?.Cursor.TurnPendingObject();
				break;
			case JoyButton.B when button.Pressed && InPark() && !_buttonMode && ParkUi?.Cursor.CancelPadTool() == true:
				break;
			case JoyButton.B when _buttonMode:
				if ( button.Pressed ) ReturnToPark();
				break;
			case JoyButton.B:
				if ( button.Pressed && !Walking && UiWindowStack.TryCloseTop() ) break;
				Press( Key.Escape, button.Pressed );
				break;
			case JoyButton.Start:
				if ( button.Pressed && (InPark() || Walking || (GetTree().Paused && !UiWindowStack.BlocksCamera)) &&
					GetTree().Root.FindChild( "PauseMenu", true, false ) is PauseMenu pause )
					pause.ToggleGameMenu();
				break;
			case JoyButton.Back:
				if ( button.Pressed && !GetTree().Paused && (InPark() || UiWindowStack.Count == 1) &&
					ParkUi is {} ui )
					ui.Build.ToggleParkMap();
				break;
			case JoyButton.Y when button.Pressed && !GetTree().Paused &&
				GetTree().GetFirstNodeInGroup( "park_toolbar_popup" ) is Control { Visible: true }:
				UiWindowStack.TryCloseTop();
				ReturnToPark();
				break;
			case JoyButton.Y when button.Pressed && InPark():
				_triangleTime = 0;
				_triangleDevice = button.Device;
				break;
			case JoyButton.Y when !button.Pressed && _triangleDevice == button.Device:
				_triangleDevice = null;
				if ( !InPark() ) break;
				if ( _buttonMode ) ReturnToPark();
				else
				{
					_buttonMode = true;
					_focused = null;
					JumpToButton( Vector2I.Zero );
				}
				break;
			case JoyButton.LeftShoulder or JoyButton.RightShoulder:
				int step = button.ButtonIndex == JoyButton.LeftShoulder ? -1 : 1;
				if ( Walking ) break;
				// Over the park they turn the view; the camera itself reads them in smooth mode.
				if ( InPark() && !_buttonMode )
				{
					if ( button.Pressed && GameOptions.RotationMode == CameraRotationMode.Step90Degrees )
					{
						if ( step < 0 ) Camera?.RotateLeft90();
						else Camera?.RotateRight90();
					}
				}
				else if ( InPark() ) Press( step < 0 ? Key.Left : Key.Right, button.Pressed );
				else if ( button.Pressed ) ChangeTab( step );
				break;
		}
		GetViewport().SetInputAsHandled();
	}

	internal void ReturnToPark()
	{
		_buttonMode = false;
		_focused = null;
		_heldDirection = Vector2I.Zero;
	}

	private void Click( MouseButton button, bool pressed )
	{
		// Outside the park square, a click goes to the framed button.
		if ( pressed && !InPark() && !Walking && _focused == null )
		{
			JumpToButton( Vector2I.Zero );
			return;
		}
		if ( !(InPark() && !_buttonMode) && _focused != null && IsInstanceValid( _focused ) &&
			SecondScreen.Instance is { } lower && lower.Shows( _focused ) )
		{
			lower.Click( _focused.GetGlobalTransformWithCanvas() * (_focused.Size / 2f), button, pressed );
			return;
		}
		var at = InPark() && !_buttonMode ? Centre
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

	private enum Hints { Path, Extend, Grid, ParkButtons, Menu, Walk, Place, Series, Tool, Catalogue, Mystery }


	private sealed partial class PadOverlay : Control
	{
		public float BarPixels;
		public bool InHud;
		public bool Reticle;
		public bool Plate;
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

		// Keep the button's own hover art visible. Tuck the markers inside
		// the viewport when the selected control touches an edge.
		private void DrawFocus( Rect2 bounds )
		{
			float r = Mathf.Clamp( bounds.Size.Y * 0.18f, 6, 12 );
			float y = Mathf.Clamp( bounds.GetCenter().Y, r + 4, Size.Y - r - 4 );
			for ( int side = -1; side <= 1; side += 2 )
			{
				float edge = side < 0 ? bounds.Position.X : bounds.End.X;
				float x = Mathf.Clamp( edge + side * 4, r + 5, Size.X - r - 5 );
				var tip = new Vector2( x, y );
				var tail = tip + Vector2.Right * side * r * 0.8f;
				var points = new[] { tail + Vector2.Up * r, tip, tail + Vector2.Down * r };
				DrawPolyline( points, UiTheme.Color( "pad/draw_polyline" ), 8, true );
				DrawPolyline( points, UiTheme.Color( "pad/draw_polyline_2" ), 4, true );
			}
		}

		public override void _Draw()
		{
			if ( Frame is { } frame ) DrawFocus( frame );
			if ( Reticle )
			{
				var centre = Size / 2;
				DrawCircle( centre, 10, UiTheme.Color( "pad/draw_circle" ), false, 5, true );
				DrawCircle( centre, 10, Colors.White, false, 2, true );
				DrawCircle( centre, 2.5f, Colors.White, antialiased: true );
			}
			if ( Hints is not { } hints )
				return;

			// Each entry: the pictures of content/input to show, then what they do.
			(string[] Icons, string Label)[] items = hints switch
			{
				GamepadControls.Hints.Grid => new[]
				{
					(One( "cross" ), T( "Select", "Sélectionner" )), (One( "triangle" ), T( "Toolbar", "Barre" )),
					(One( "triangle" ), T( "Hold for actions", "Maintenir pour les actions" )), (One( "square" ), T( "Duplicate", "Dupliquer" )),
					(One( "share" ), T( "Map", "Carte" )), (One( "options" ), "Pause"),
				},
				GamepadControls.Hints.Place or GamepadControls.Hints.Series => new[]
				{
					(One( "cross" ), T( "Place", "Poser" )), (One( "circle" ), T( "Rotate (hold: cancel)", "Pivoter (maintenir : annuler)" )),
					(new[] { "l1", "r1" }, T( "Turn view", "Tourner la vue" )),
					(One( "square" ), hints == GamepadControls.Hints.Series ? T( "End series", "Arrêter la série" ) : T( "Repeat", "Poser en série" )),
				},
				GamepadControls.Hints.Catalogue or GamepadControls.Hints.Mystery => new[]
				{
					(One( "dpad" ), T( "Choose", "Choisir" )), (One( "cross" ), hints == GamepadControls.Hints.Mystery ? T( "Reveal", "Révéler" ) : T( "Buy", "Acheter" )),
					(One( "circle" ), T( "Back", "Retour" )), (new[] { "l1", "r1" }, T( "Category", "Catégorie" )),
				},
				GamepadControls.Hints.Path or GamepadControls.Hints.Extend => new[]
				{
					(One( "cross" ), hints == GamepadControls.Hints.Path ? T( "Lay path", "Poser le chemin" ) : T( "Extend", "Prolonger" )),
					(One( "circle" ), hints == GamepadControls.Hints.Path ? T( "Cancel", "Annuler" ) : T( "Finish", "Terminer" )),
					(One( "triangle" ), T( "Toolbar / hold for actions", "Barre / maintenir pour les actions" )),
				},
				GamepadControls.Hints.Tool => new[]
				{
					(One( "dpad" ), T( "Move", "Déplacer" )), (One( "cross" ), T( "Confirm", "Valider" )),
					(One( "circle" ), T( "Cancel", "Annuler" )), (One( "triangle" ), T( "Toolbar", "Barre" )),
				},
				GamepadControls.Hints.Walk => new[]
				{
					(One( "dpad" ), T( "Walk", "Marcher" )), (One( "r" ), T( "Look", "Regarder" )), (One( "circle" ), T( "Leave", "Sortir" )),
				},
				GamepadControls.Hints.ParkButtons => new[]
				{
					(One( "dpad" ), T( "Choose", "Choisir" )), (One( "cross" ), T( "Confirm", "Valider" )),
					(One( "triangle" ), T( "Back to the park", "Retour au parc" )), (One( "share" ), T( "Map", "Carte" )), (One( "options" ), "Pause"),
				},
				_ => new[]
				{
					(One( "dpad" ), T( "Choose", "Choisir" )), (One( "cross" ), T( "Confirm", "Valider" )), (One( "circle" ), T( "Back", "Retour" )),
					(new[] { "l1", "r1" }, T( "Tabs", "Onglets" )),
				},
			};

			var font = ThemeDB.FallbackFont;
			const int size = 24;
			const float icon = 46, gap = 8, between = 26;
			float Width( (string[] Icons, string Label) item )
				=> item.Icons.Length * icon + gap + font.GetStringSize( item.Label, HorizontalAlignment.Left, -1, size ).X + between;

			bool docked = InHud && BarPixels > 0;
			float area = docked ? Size.X * 0.41f : Size.X;
			float height = docked ? BarPixels : 64;
			int rows = docked && items.Sum( Width ) > area - 20 ? 2 : 1;
			int split = (items.Length + 1) / 2;
			float rowWidth = rows == 1 ? items.Sum( Width ) : Mathf.Max( items.Take( split ).Sum( Width ), items.Skip( split ).Sum( Width ) );
			float scale = Mathf.Min( 1, Mathf.Min( (area - 22) / rowWidth, (height - 6) / (rows * icon) ) );
			// A plate only over the park; the other screens show the prompts bare.
			if ( Plate )
				DrawRect( new Rect2( 0, Size.Y - height, rowWidth * scale + 20, height ), UiTheme.Color( "pad/rect2" ) );
			DrawSetTransform( new Vector2( 12, Size.Y - height / 2 ), 0, Vector2.One * scale );
			float x = 0, y = rows == 1 ? 0 : -icon / 2;
			for ( int i = 0; i < items.Length; i++ )
			{
				if ( rows == 2 && i == split ) { x = 0; y = icon / 2; }
				var item = items[i];
				float end = x + Width( item );
				foreach ( var name in item.Icons )
				{
					DrawTextureRect( Picture( name ), new Rect2( x, y - icon / 2f, icon, icon ), false );
					x += icon;
				}
				DrawString( font, new Vector2( x + gap, y + 8 ), item.Label, HorizontalAlignment.Left, -1, size, Colors.White );
				x = end;
			}
			DrawSetTransform( Vector2.Zero );
		}

		private static string[] One( string name ) => new[] { name };

		// PlayStation prompts by JulioCacko (CC0): content/input/LICENSE.txt.
		private readonly Dictionary<string, Texture2D> _pictures = new();

		private Texture2D Picture( string name )
		{
			var path = GameOptions.PadIcon( name );
			return _pictures.TryGetValue( path, out var picture ) ? picture : _pictures[path] = GD.Load<Texture2D>( path );
		}
	}
}
