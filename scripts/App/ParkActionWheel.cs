using Godot;
using System.Collections.Generic;

// A controller and mouse view of the same actions used by the object's context menu.
internal sealed partial class ParkActionWheel : Control
{
	private ObjectInteractor? _target;
	private List<ObjectInteractor.WheelItem> _items = new();
	private int _selected = -1;
	private Vector2 _stick;
	private int _device;
	private Vector2? _pointer;
	private float Radius => Mathf.Min( Size.X, Size.Y ) * 0.305f;
	private Vector2 Centre => _pointer?.Clamp( new Vector2( 1.36f, 1.08f ) * Radius,
		Size - new Vector2( 1.36f, 1.30f ) * Radius ) ?? Size / 2;
	private static bool French => GameOptions.Language == GameLanguage.French;

	public override void _Ready()
	{
		Name = "ParkActionWheel";
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		MouseFilter = MouseFilterEnum.Stop;
		Resized += QueueRedraw;
		Hide();
	}

	public void Open( ObjectInteractor target, int device, Vector2? pointer = null )
	{
		_items = target.WheelItems();
		if ( _items.Count == 0 ) return;
		// Put demolition below the centre, away from the first action.
		int remove = _items.FindIndex( item => item.Destructive );
		if ( remove >= 0 )
		{
			var action = _items[remove];
			_items.RemoveAt( remove );
			_items.Insert( (_items.Count + 1) / 2, action );
		}
		_target = target;
		_device = device;
		_pointer = pointer;
		_selected = -1;
		_stick = Vector2.Zero;
		UiWindowStack.Push( Close );
		Show();
		QueueRedraw();
	}

	private bool ValidTarget => IsInstanceValid( _target ) && _target!.IsInsideTree() &&
		_target.Target is { } parent && !parent.IsQueuedForDeletion() && parent.IsVisibleInTree();

	public override void _Process( double delta )
	{
		if ( Visible && (!ValidTarget || GetTree().Paused) ) Close();
	}

	public void Close()
	{
		if ( !Visible ) return;
		UiWindowStack.Remove( Close );
		Hide();
		_target = null;
	}

	public override void _ExitTree() => Close();

	public void Handle( InputEvent ev )
	{
		if ( ev is InputEventKey { Pressed: true, Keycode: Key.Escape } ||
			ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } )
		{
			Close();
			return;
		}
		if ( _pointer.HasValue )
		{
			if ( ev is InputEventMouse mouse )
			{
				Vector2 delta = mouse.Position - Centre;
				float distance = delta.Length() / Radius;
				Select( distance < 0.32f || distance > 1.07f ? -1 : Sector( delta ) );
				if ( ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } )
				{
					if ( _selected < 0 ) Close();
					else Confirm();
				}
			}
			return;
		}
		if ( ev.Device != _device ) return;
		if ( ev is InputEventJoypadMotion axis )
		{
			if ( axis.Axis == JoyAxis.LeftX ) _stick.X = axis.AxisValue;
			else if ( axis.Axis == JoyAxis.LeftY ) _stick.Y = axis.AxisValue;
			else return;
			if ( _stick.Length() < 0.5f ) return;
			Select( Sector( _stick ) );
			return;
		}
		if ( ev is not InputEventJoypadButton { Pressed: true } button ) return;
		switch ( button.ButtonIndex )
		{
			case JoyButton.B or JoyButton.X or JoyButton.Y or JoyButton.Start:
				Close();
				break;
			case JoyButton.DpadLeft or JoyButton.DpadUp or JoyButton.DpadRight or JoyButton.DpadDown:
				int step = button.ButtonIndex is JoyButton.DpadLeft or JoyButton.DpadUp ? -1 : 1;
				Select( _selected < 0 ? 0 : Mathf.PosMod( _selected + step, _items.Count ) );
				break;
			case JoyButton.A when _selected >= 0 && ValidTarget:
				Confirm();
				break;
		}
	}

	private int Sector( Vector2 direction ) => Mathf.PosMod(
		Mathf.RoundToInt( (direction.Angle() + Mathf.Pi / 2) / Mathf.Tau * _items.Count ), _items.Count );

	private void Confirm()
	{
		var item = _items[_selected];
		if ( item.Disabled || !ValidTarget ) return;
		var target = _target!;
		Close();
		target.HandleContextMenuAction( item.Id );
	}

	private void Select( int index )
	{
		if ( index == _selected ) return;
		_selected = index;
		QueueRedraw();
	}

	public override void _Draw()
	{
		if ( _items.Count == 0 ) return;
		var center = Centre;
		float radius = Radius;
		float arc = Mathf.Tau / _items.Count;
		DrawRect( new Rect2( Vector2.Zero, Size ), new Color( 0, 0.04f, 0.1f, 0.22f ) );
		void Caption( Vector2 at, string text, float width, int size, Color colour )
		{
			var font = ThemeDB.FallbackFont;
			while ( size > 10 && font.GetStringSize( text, HorizontalAlignment.Left, -1, size ).X > width ) size--;
			DrawString( font, at + new Vector2( -width/2, size*0.34f ), text, HorizontalAlignment.Center, width, size, colour );
		}
		int fontSize = Mathf.Max( 12, Mathf.RoundToInt( radius * 0.078f ) );
		for ( int i = 0; i < _items.Count; i++ )
		{
			var item = _items[i];
			bool selected = i == _selected;
			float angle = i * arc - Mathf.Pi/2;
			var direction = Vector2.FromAngle( angle );
			var origin = center + direction * radius * (selected ? 0.063f : 0.014f);
			var points = new Vector2[67];
			for ( int j = 0; j <= 32; j++ )
			{
				float a = angle + (j/32f - 0.5f) * arc;
				float side = 1 - j/16f;
				points[j] = origin + Vector2.FromAngle( a + side*0.012f ) * radius;
				points[65-j] = origin + Vector2.FromAngle( a + side*0.036f ) * radius * 0.32f;
			}
			points[66] = points[0];
			var color = new Color( item.Disabled ? "526573" : item.Destructive ? "be3945" : selected ? "168dda" : "095d9a" );
			DrawColoredPolygon( points[..66], color );
			DrawPolyline( points, selected ? Colors.White : new Color( 1,1,1,0.35f ), selected ? 4 : 1.5f, true );
			Vector2 pos = origin + direction * radius * 0.65f;
			var ink = item.Disabled ? new Color( "bac6cd" ) : Colors.White;
			Caption( pos + Vector2.Down*radius*0.062f, item.ShortLabel ?? item.Label, radius*0.48f, fontSize, ink );
			DrawSymbol( pos - Vector2.Down*radius*0.077f, radius*0.057f, item.Id, ink );
		}
		DrawCircle( center, radius*0.29f, new Color( "082a47" ) );
		DrawCircle( center, radius*0.29f, new Color( "80cff6" ), false, 2, true );
		if ( _selected < 0 )
			Caption( center, French ? "Choisir" : "Choose", radius*0.5f, fontSize, Colors.White );
		else
		{
			var direction = Vector2.FromAngle( _selected*arc - Mathf.Pi/2 );
			DrawCircle( center + direction*radius*0.17f, radius*0.068f, Colors.White, true, -1, true );
		}
		string hint = French ? "Stick ou croix directionnelle     ×  Valider     ○  Annuler" : "Stick or D-pad     ×  Confirm     ○  Cancel";
		if ( _pointer.HasValue ) hint = French ? "Clic gauche   Valider     Clic droit   Annuler" : "Left click   Confirm     Right click   Cancel";
		if ( _selected >= 0 ) hint = _items[_selected].Label;
		var bar = new Rect2( center + new Vector2( -radius*1.35f, radius*1.09f ), new Vector2( radius*2.7f, radius*0.2f ) );
		DrawRect( bar, new Color( "082a47" ) );
		Caption( bar.GetCenter(), hint, bar.Size.X*0.95f, fontSize, Colors.White );
	}

	private void DrawSymbol( Vector2 p, float r, int id, Color ink )
	{
		void Line( float x, float y, float u, float v ) =>
			DrawLine( p + new Vector2(x,y)*r, p + new Vector2(u,v)*r, ink, r*0.19f, true );
		switch ( id )
		{
			case ObjectInteractor.MenuCallEngineerId:
				DrawArc( p + new Vector2(-0.42f,-0.42f)*r, r*0.55f, -0.5f, 3.65f, 20, ink, r*0.23f, true );
				Line(0,0,0.9f,0.9f);
				break;
			case ObjectInteractor.MenuFinanceId:
				for ( int i=0; i<3; i++ ) Line(-0.7f+i*0.7f,0.8f,-0.7f+i*0.7f,0.15f-i*0.55f);
				break;
			case ObjectInteractor.MenuQueueId:
				Line(-1,-0.8f,1,-0.8f); Line(1,-0.8f,1,0); Line(1,0,-1,0); Line(-1,0,-1,0.8f); Line(-1,0.8f,1,0.8f);
				break;
			case ObjectInteractor.MenuOpinionsId:
				DrawRect( new Rect2( p-new Vector2(1,0.8f)*r, new Vector2(2,1.3f)*r ), ink, false, r*0.18f );
				Line(-0.5f,0.5f,-0.5f,1); Line(-0.5f,1,0,0.5f);
				break;
			case ObjectInteractor.MenuDestroyId:
				Line(-1,-0.6f,1,-0.6f); Line(-0.4f,-0.9f,0.4f,-0.9f);
				Line(-0.7f,-0.4f,-0.55f,0.9f); Line(0.7f,-0.4f,0.55f,0.9f);
				Line(-0.55f,0.9f,0.55f,0.9f); Line(0,-0.3f,0,0.65f);
				break;
			case ObjectInteractor.MenuOpenCloseId:
				DrawArc( p,r*0.85f,-0.95f,Mathf.Pi+0.95f,36,ink,r*0.2f,true );
				Line(0,-1,0,0);
				break;
			case ObjectInteractor.MenuRideSettingsId:
				for ( int j=-1; j<=1; j++ )
				{
					Line(-1,j*0.7f,1,j*0.7f);
					DrawCircle( p+new Vector2( j==0 ? 0.45f : -0.45f,j*0.7f )*r,r*0.25f,ink );
				}
				break;
			case ObjectInteractor.MenuEditEntranceId:
				Line(-0.8f,1,-0.8f,-1); Line(-0.8f,-1,0.8f,-1); Line(0.8f,-1,0.8f,1);
				Line(0,1,0,-0.45f); Line(0,-0.45f,-0.43f,0); Line(0,-0.45f,0.43f,0);
				break;
			default:
				DrawColoredPolygon( new[] {p+new Vector2(-0.6f,-1)*r,p+new Vector2(1,0)*r,p+new Vector2(-0.6f,1)*r},ink );
				break;
		}
	}
}
