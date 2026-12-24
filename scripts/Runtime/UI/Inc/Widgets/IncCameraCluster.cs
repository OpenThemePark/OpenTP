using Godot;
using System;

/// <summary>Right end of the bottom bar: compass, turn, zoom and the game menu.</summary>
public sealed partial class IncCameraCluster : HBoxContainer
{
	private enum Glyph { Compass, TurnLeft, TurnRight, ZoomOut, ZoomIn, Menu }

	private GameUiContext _context = null!;
	private RoundAction _compass = null!;

	public void Init( GameUiScale scale, GameUiContext context, Action openMenu )
	{
		_context = context;
		MouseFilter = MouseFilterEnum.Ignore;
		AnchorLeft = AnchorRight = AnchorTop = AnchorBottom = 1f;
		GrowHorizontal = GrowDirection.Begin;
		OffsetRight = -scale.F( 10 );
		OffsetLeft = OffsetRight;
		OffsetBottom = -scale.F( 9 );
		OffsetTop = -scale.F( 53 );
		AddThemeConstantOverride( "separation", scale.I( 6 ) );

		float size = scale.F( 44 );
		_compass = Add( Glyph.Compass, "North up", size, () => _context.ParkCamera?.ResetNorth() );
		Add( Glyph.TurnLeft, "Turn left", size, () => _context.ParkCamera?.RotateLeft90() );
		Add( Glyph.TurnRight, "Turn right", size, () => _context.ParkCamera?.RotateRight90() );
		Add( Glyph.ZoomOut, "Zoom out", size, () => _context.ParkCamera?.ZoomOutStep() );
		Add( Glyph.ZoomIn, "Zoom in", size, () => _context.ParkCamera?.ZoomInStep() );
		Add( Glyph.Menu, "Game menu", size, openMenu );
	}

	private RoundAction Add( Glyph glyph, string tooltip, float size, Action pressed )
	{
		var button = new RoundAction( glyph )
		{
			Name = $"hud_{glyph}", TooltipText = tooltip, CustomMinimumSize = new Vector2( size, size ),
		};
		button.Pressed += () => UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
		button.Pressed += pressed;
		AddChild( button );
		return button;
	}

	public override void _Process( double delta )
	{
		if ( _context.ParkCamera == null || Mathf.IsEqualApprox( _compass.North, -_context.ParkCamera.OrbitYaw ) )
			return;
		_compass.North = -_context.ParkCamera.OrbitYaw;
		_compass.QueueRedraw();
	}

	private sealed partial class RoundAction : Button
	{
		private readonly Glyph _glyph;
		public float North;

		public RoundAction( Glyph glyph )
		{
			_glyph = glyph;
			FocusMode = FocusModeEnum.None;
			MouseDefaultCursorShape = CursorShape.PointingHand;
			foreach ( var state in new[] { "normal", "hover", "pressed", "focus" } )
				AddThemeStyleboxOverride( state, new StyleBoxEmpty() );
			MouseEntered += QueueRedraw;
			MouseExited += QueueRedraw;
		}

		public override void _Draw()
		{
			var c = Size / 2f;
			float r = Mathf.Min( Size.X, Size.Y ) / 2f - 3f, u = r / 40f;
			DrawCircle( c, r, IsHovered() ? new Color( "2f86c8" ) : new Color( "17466e" ), antialiased: true );
			DrawArc( c, r, 0, Mathf.Tau, 48, IncHudOverlay.EdgeColour, 3f, true );
			var white = Colors.White;
			switch ( _glyph )
			{
				case Glyph.Compass:
					DrawSetTransform( c, North );
					DrawColoredPolygon( new[] { new Vector2( 0, -28 ) * u, new Vector2( 9, 0 ) * u, new Vector2( -9, 0 ) * u }, new Color( "ff5d52" ) );
					DrawColoredPolygon( new[] { new Vector2( 0, 28 ) * u, new Vector2( 9, 0 ) * u, new Vector2( -9, 0 ) * u }, white );
					DrawSetTransform( Vector2.Zero );
					break;
				case Glyph.TurnLeft or Glyph.TurnRight:
					float side = _glyph == Glyph.TurnLeft ? -1f : 1f;
					DrawSetTransform( c, 0, new Vector2( side, 1 ) );
					DrawArc( Vector2.Zero, 17 * u, Mathf.Pi * 0.75f, Mathf.Pi * 2f, 32, white, 6 * u, true );
					DrawColoredPolygon( new[] { new Vector2( 8, -1 ) * u, new Vector2( 26, -1 ) * u, new Vector2( 17, 13 ) * u }, white );
					DrawSetTransform( Vector2.Zero );
					break;
				case Glyph.ZoomOut or Glyph.ZoomIn:
					DrawRect( new Rect2( c - new Vector2( 18, 4 ) * u, new Vector2( 36, 8 ) * u ), white );
					if ( _glyph == Glyph.ZoomIn )
						DrawRect( new Rect2( c - new Vector2( 4, 18 ) * u, new Vector2( 8, 36 ) * u ), white );
					break;
				case Glyph.Menu:
					foreach ( float y in new[] { -12f, 0f, 12f } )
						DrawRect( new Rect2( c + new Vector2( -17, y - 3 ) * u, new Vector2( 34, 6 ) * u ), white );
					break;
			}
		}
	}
}
