using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One set of pad buttons for the game's windows, instead of a cursor: up and down go through
/// the lines, left and right change a value, confirm presses the line, the shoulders change tab,
/// the left face button asks for help and back closes. Their pictures are drawn on the window.
/// </summary>
internal sealed partial class PadWindow : Control
{
	private const string Group = "pad_window";
	private Control? _line;

	/// <summary>Windows register themselves as they appear; the catalogue and the objectives bind their own.</summary>
	public static void Watch( SceneTree tree )
		=> tree.NodeAdded += node =>
		{
			if ( node is IncParkWindow or IncHireStaffDialog or IncAttractionListDialog or IncResearchLabDialog or
				IncParkAwardsDialog or RideDialog or IncPersonnelFileDialog or IncSaveDialog )
				node.AddToGroup( Group );
		};

	/// <summary>The window on screen, or null.</summary>
	public static Control? Open( SceneTree tree )
		=> tree.GetNodesInGroup( Group ).OfType<Control>()
			.LastOrDefault( w => w.IsVisibleInTree() && (Lines( w ).Count > 0 || Named( w, "window_close" ) != null) );

	private static IEnumerable<Control> All( Node node )
	{
		foreach ( var child in node.GetChildren() )
		{
			if ( child is PadWindow || child is CanvasItem { Visible: false } )
				continue;
			if ( child is Control control )
				yield return control;
			foreach ( var inner in All( child ) )
				yield return inner;
		}
	}

	private static Control? Named( Control window, string group ) => All( window ).FirstOrDefault( c => c.IsInGroup( group ) );
	private static List<Control> Tabs( Control window ) => All( window ).Where( c => c.IsInGroup( "window_tab" ) ).ToList();

	private static List<Control> Lines( Control window )
	{
		// A question asked over the window keeps the buttons until it is answered.
		var root = All( window ).LastOrDefault( c => c.IsInGroup( "window_overlay" ) ) ?? window;
		return All( root )
			.Where( c => c is BaseButton { Disabled: false } or IncMd2Button { Disabled: false } or
				Godot.Range { MouseFilter: MouseFilterEnum.Stop } and not ScrollBar or Tree or ItemList or LineEdit )
			.Where( c => c.GetParent() is not SpinBox && c.Size.X > 0 &&
				!c.IsInGroup( "window_tab" ) && !c.IsInGroup( "window_help" ) && !c.IsInGroup( "window_close" ) )
			.OrderBy( c => Mathf.RoundToInt( c.GetGlobalRect().GetCenter().Y / 12 ) ).ThenBy( c => c.GetGlobalRect().Position.X )
			.ToList();
	}

	private static void Press( Control target )
	{
		switch ( target )
		{
			case CheckBox or CheckButton:
				var box = (BaseButton)target;
				box.ButtonPressed = !box.ButtonPressed;
				break;
			case BaseButton button: button.EmitSignal( BaseButton.SignalName.Pressed ); break;
			case IncMd2Button model: model.EmitSignal( "Pressed" ); break;
			case Tree tree when tree.GetSelected() != null: tree.EmitSignal( Tree.SignalName.ItemActivated ); break;
			case ItemList list when list.GetSelectedItems() is [var index, ..]:
				list.EmitSignal( ItemList.SignalName.ItemActivated, index );
				break;
			case LineEdit edit: edit.GrabFocus(); break;
		}
	}

	private Control? Current( List<Control> lines )
		=> _line != null && IsInstanceValid( _line ) && lines.Contains( _line ) ? _line : lines.FirstOrDefault();

	/// <summary>A direction of the D-pad or the left stick.</summary>
	public void Move( Control window, Vector2I direction )
	{
		var lines = Lines( window );
		if ( Current( lines ) is not { } line )
			return;
		if ( direction.X != 0 )
		{
			switch ( line )
			{
				case Godot.Range range:
					range.Value += direction.X * Mathf.Max( range.Step, (range.MaxValue - range.MinValue) / 40 );
					return;
				case OptionButton option when option.ItemCount > 0:
					option.Select( Mathf.PosMod( option.Selected + direction.X, option.ItemCount ) );
					option.EmitSignal( OptionButton.SignalName.ItemSelected, option.Selected );
					return;
			}
		}
		// Up and down walk a list's rows before leaving it.
		if ( direction.Y != 0 && line is Tree tree && tree.GetRoot() is { } root )
		{
			int row = (tree.GetSelected()?.GetIndex() ?? -1) + direction.Y;
			if ( row >= 0 && row < root.GetChildCount() )
			{
				tree.SetSelected( root.GetChild( row ), 0 );
				tree.ScrollToItem( root.GetChild( row ) );
				_line = line;
				return;
			}
		}
		int step = direction.Y != 0 ? direction.Y : direction.X;
		_line = lines[Mathf.Clamp( lines.IndexOf( line ) + step, 0, lines.Count - 1 )];
		for ( var up = _line.GetParent(); up != null; up = up.GetParent() )
			if ( up is ScrollContainer scroll ) scroll.EnsureControlVisible( _line );
	}

	/// <summary>A face or shoulder button; false for those the window leaves to the game.</summary>
	public bool Button( Control window, JoyButton button )
	{
		switch ( button )
		{
			case JoyButton.A:
				if ( Current( Lines( window ) ) is { } line ) Press( line );
				return true;
			case JoyButton.X:
				if ( Named( window, "window_help" ) is BaseButton { Disabled: false } help ) Press( help );
				return true;
			case JoyButton.LeftShoulder or JoyButton.RightShoulder:
				var tabs = Tabs( window );
				if ( tabs.Count > 1 )
				{
					int at = Mathf.Max( 0, tabs.FindIndex( t => t.HasMeta( "tab_open" ) && t.GetMeta( "tab_open" ).AsBool() ) );
					Press( tabs[Mathf.PosMod( at + (button == JoyButton.LeftShoulder ? -1 : 1), tabs.Count )] );
					_line = null;
				}
				return true;
			case JoyButton.Y or JoyButton.RightStick:
				return true;
			default:
				return false;
		}
	}

	/// <summary>Moves the marks onto the window that has them.</summary>
	public void Follow( Control? window, bool pad, double delta )
	{
		Visible = window != null && pad;
		if ( window == null )
			return;
		if ( GetParent() != window )
		{
			if ( GetParent() != null ) GetParent().RemoveChild( this );
			window.AddChild( this );
			_line = null;
		}
		MoveToFront();
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		foreach ( int device in Input.GetConnectedJoypads() )
		{
			float push = Input.GetJoyAxis( device, JoyAxis.RightY );
			if ( Mathf.Abs( push ) > 0.25f )
				foreach ( var scroll in All( window ).OfType<ScrollContainer>() )
					scroll.ScrollVertical += Mathf.RoundToInt( push * 900 * (float)delta );
		}
		QueueRedraw();
	}

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		TextureFilter = TextureFilterEnum.LinearWithMipmaps;
		ProcessMode = ProcessModeEnum.Always;
	}

	public override void _Draw()
	{
		if ( GetParent() is not Control window )
			return;
		var back = GetGlobalTransform().AffineInverse();
		Rect2 Area( Control control ) => back * control.GetGlobalTransform() * new Rect2( Vector2.Zero, control.Size );
		void Picture( string prompt, Vector2 centre, float size = 44 )
			=> DrawTextureRect( GD.Load<Texture2D>( GameOptions.PadIcon( prompt ) ),
				new Rect2( centre - Vector2.One * size / 2, Vector2.One * size ), false );

		if ( Current( Lines( window ) ) is { } line )
		{
			var area = Area( line ).Grow( 4 );
			DrawRect( area, UiTheme.Color( "pad/draw_rect" ) );
			DrawRect( new Rect2( area.Position, new Vector2( 6, area.Size.Y ) ), UiTheme.Color( "pad/vector2" ) );
			Picture( "cross", new Vector2( area.Position.X - 24, area.GetCenter().Y ) );
		}
		if ( Named( window, "window_help" ) is BaseButton { Disabled: false } help )
			Picture( "square", Area( help ).GetCenter() + new Vector2( 0, Area( help ).Size.Y * 0.7f ), 34 );
		var tabs = Tabs( window );
		if ( tabs.Count > 1 )
		{
			var first = Area( tabs[0] );
			var last = Area( tabs[^1] );
			Picture( "l1", new Vector2( first.Position.X - 34, first.GetCenter().Y ) );
			Picture( "r1", new Vector2( last.End.X + 34, last.GetCenter().Y ) );
		}
	}
}
