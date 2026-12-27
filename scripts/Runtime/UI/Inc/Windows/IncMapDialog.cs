using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Park Map and Overview Map (UITEXT 852, 853). The park map draws the tiles of the park with the
/// original 2dmap pictures on the attractions, staff and visitors; the overview is the park
/// itself seen from above. A click moves the camera there. The drawing is OpenTPI's own, not a
/// port of the native map screen.
/// </summary>
internal sealed partial class IncMapDialog : IncParkWindow
{
	private bool _overview;

	private static readonly (string SubDir, string Picture, int Caption, string Colour)[] Kinds =
	{
		("rides", "map_ride", 342, "ff5a4a"),
		("shops", "map_shop", 343, "ffb02e"),
		("sideshow", "map_sshow", 344, "c46bff"),
		("features", "map_feature", 345, "4fd1ff"),
		("facilities", "map_facility", 346, "f4f4f4"),
	};
	private readonly HashSet<string> _hidden = new();

	/// <summary>A park map that stays up to date and drags the camera along.</summary>
	public Control CreateLiveMap() => new MapCanvas( this, overview: false, live: true );

	public void Open( bool overview )
	{
		_overview = overview;
		Open();
	}

	protected override string Caption => S( _overview ? 853 : 852 );

	protected override string Explanation => T( "Click the map to look at that place.", "Cliquez sur la carte pour voir cet endroit." );

	protected override void Fill( VBoxContainer content )
	{
		var columns = Row( 16 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		content.AddChild( columns );

		var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		frame.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen() );
		columns.AddChild( frame );
		var canvas = new MapCanvas( this, _overview ) { Name = "Map" };
		frame.AddChild( canvas );

		var legend = Screen( columns, expand: false, width: 300 );
		foreach ( var (subDir, picture, caption, colour) in Kinds )
			Entry( legend, subDir, S( caption ), new Color( colour ), Picture( picture ) );
		Entry( legend, "staff", S( 826 ), UiTheme.Color( "map/staff" ) );
		Entry( legend, "visitors", S( 837 ), UiTheme.Color( "map/visitors" ) );
		// The other views of the same menu.
		legend.AddChild( new Control { SizeFlagsVertical = SizeFlags.ExpandFill } );
		legend.AddChild( Push( "OtherMap", S( _overview ? 852 : 853 ), () => Callable.From( () => Open( !_overview ) ).CallDeferred() ) );
		Live( canvas.QueueRedraw );
	}

	private static Texture2D? Picture( string name )
		=> TpiLoader.TextureExists( $"2dmap/{name}.fsh" ) ? TpiLoader.LoadTexture( $"2dmap/{name}.fsh" ) : null;

	private void Entry( VBoxContainer legend, string key, string text, Color colour, Texture2D? picture = null )
	{
		var box = new CheckBox { Name = key, Text = text, ButtonPressed = !_hidden.Contains( key ), FocusMode = FocusModeEnum.None };
		box.AddThemeFontSizeOverride( "font_size", 24 );
		box.Icon = picture;
		box.ExpandIcon = picture != null;
		box.CustomMinimumSize = new Vector2( 0, 44 );
		foreach ( var state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color" } )
			box.AddThemeColorOverride( state, colour );
		box.Toggled += shown =>
		{
			if ( shown )
				_hidden.Remove( key );
			else
				_hidden.Add( key );
		};
		legend.AddChild( box );
	}

	private sealed partial class MapCanvas : Control
	{
		private readonly IncMapDialog _map;
		private readonly bool _overview;
		private readonly Dictionary<string, Texture2D?> _pictures = new();
		/// <summary>The park in the world's ground plane (X, Z).</summary>
		private Rect2 _area;
		private readonly List<(Vector2 Centre, Color Colour)> _tiles = new();
		private SubViewport? _view;

		private readonly bool _live;
		private double _sinceDraw, _sinceMeasure;

		public MapCanvas( IncMapDialog map, bool overview, bool live = false )
		{
			_live = live;
			_map = map;
			_overview = overview;
			ClipContents = true;
			SizeFlagsHorizontal = SizeFlags.ExpandFill;
			SizeFlagsVertical = SizeFlags.ExpandFill;
			MouseDefaultCursorShape = CursorShape.PointingHand;
			TextureFilter = TextureFilterEnum.Linear;
		}

		public override void _Ready()
		{
			Measure();
			foreach ( var kind in Kinds )
				_pictures[kind.SubDir] = Picture( kind.Picture );
			if ( _overview )
				// The camera needs the size the layout gives the canvas.
				Callable.From( Photograph ).CallDeferred();
		}

		public override void _Process( double delta )
		{
			if ( !_live || !IsVisibleInTree() )
				return;
			_sinceDraw += delta;
			_sinceMeasure += delta;
			// Paths and queues are laid while the map is up.
			if ( _sinceMeasure >= 1 || _tiles.Count == 0 && _sinceMeasure >= 0.2 )
			{
				_sinceMeasure = 0;
				Measure();
			}
			if ( _sinceDraw >= 0.1 )
			{
				_sinceDraw = 0;
				QueueRedraw();
			}
		}

		private void Measure()
		{
			var level = _map.Level;
			if ( !level.TryGetParkGround( out int minColumn, out int minRow, out int columns, out int rows, out var inPark ) )
				return;
			Rect2? area = null;
			_tiles.Clear();
			for ( int x = minColumn; x < minColumn + columns; x++ )
			for ( int y = minRow; y < minRow + rows; y++ )
			{
				var tile = new Vector2I( x, y );
				bool inside = inPark( x, y ), blocked = level.IsWaterOrWallTile( tile );
				// Lakes and rivers lie on cells that are not park ground, so those are drawn too.
				var world = level.MapTileCentre( tile );
				var centre = new Vector2( world.X, world.Z );
				area = area?.Expand( centre ) ?? new Rect2( centre, Vector2.Zero );
				_tiles.Add( (centre, level.IsVisitorPath( x, y ) ? UiTheme.Color( "map/is_visitor_path" )
					: level.IsQueueTile( tile ) ? UiTheme.Color( "map/is_queue_tile" )
					: !blocked ? new Color( inside ? "3d8c3a" : "24384a" )
					// base.map does not tell water from walls here.
					: inside ? UiTheme.Color( "map/color" ) : UiTheme.Color( "map/color_2" )) );
			}

			_area = (area ?? new Rect2()).Grow( TileGrid.TileWorldSize );
		}

		// Screen right is world +X and screen down world +Z, as the overview camera sees it.
		private float Scale2D => _area.Size.X <= 0 ? 1 : Mathf.Min( Size.X / _area.Size.X, Size.Y / _area.Size.Y );
		private Vector2 ToMap( Vector3 world ) => (new Vector2( world.X, world.Z ) - _area.GetCenter()) * Scale2D + Size / 2;
		private Vector2 ToGround( Vector2 point ) => (point - Size / 2) / Scale2D + _area.GetCenter();

		private void Photograph()
		{
			if ( !IsInstanceValid( this ) || Size.X < 1 || _area.Size.X <= 0 )
				return;
			_view = new SubViewport { Size = (Vector2I)Size, World3D = GetViewport().World3D,
				RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
			var centre = _area.GetCenter();
			var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = Size.Y / Scale2D, Far = 8000,
				Position = new Vector3( centre.X, 3000, centre.Y ), RotationDegrees = new Vector3( -90, 0, 0 ) };
			// The park's fog would hide everything at this height.
			if ( _map.GetTree().Root.FindChildren( "*", nameof(WorldEnvironment), true, false )
					.OfType<WorldEnvironment>().FirstOrDefault( node => node.GetViewport() == GetViewport() )?.Environment is { } air )
			{
				camera.Environment = (Godot.Environment)air.Duplicate();
				camera.Environment.FogEnabled = false;
			}
			_view.AddChild( camera );
			AddChild( _view );
			camera.MakeCurrent();
		}

		public override void _Draw()
		{
			if ( _area.Size.X <= 0 )
				return;
			if ( _view != null )
			{
				var size = (Vector2)_view.Size;
				DrawTextureRect( _view.GetTexture(), new Rect2( (Size - size) / 2, size ), false );
			}
			else if ( !_overview )
			{
				var tile = Vector2.One * (TileGrid.TileWorldSize * Scale2D + 0.6f);
				foreach ( var (centre, colour) in _tiles )
					DrawRect( new Rect2( (centre - _area.GetCenter()) * Scale2D + Size / 2 - tile / 2, tile ), colour );
			}

			var level = _map.Level;
			float icon = Mathf.Max( 30, TileGrid.TileWorldSize * Scale2D * 3 );
			foreach ( var root in level.PlacedAttractions() )
			{
				var definition = level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() );
				var kind = Kinds.FirstOrDefault( entry => entry.SubDir.Equals( definition?.SubDir, StringComparison.OrdinalIgnoreCase ) );
				if ( kind.SubDir == null || _map._hidden.Contains( kind.SubDir ) )
					continue;
				var at = ToMap( root.GlobalPosition );
				DrawCircle( at, icon * 0.55f, new Color( kind.Colour ), true, -1, true );
				if ( _pictures.GetValueOrDefault( kind.SubDir ) is { } picture )
					DrawTextureRect( picture, new Rect2( at - Vector2.One * icon / 2, Vector2.One * icon ), false );
			}

			if ( !_map._hidden.Contains( "visitors" ) && level.Visitors is { } visitors )
				foreach ( var body in visitors.GetChildren().OfType<Sprite3D>() )
					DrawCircle( ToMap( body.GlobalPosition ), 4, UiTheme.Color( "map/to_map" ), true, -1, true );
			if ( !_map._hidden.Contains( "staff" ) && level.Staff is { } staff )
				foreach ( var member in staff.Members )
				{
					var at = ToMap( member.Node.GlobalPosition );
					DrawCircle( at, 8, Colors.Black, true, -1, true );
					DrawCircle( at, 6, UiTheme.Color( "map/draw_circle" ), true, -1, true );
				}
			if ( _live && _map.GetViewport().GetCamera3D() is ParkCamera camera )
				DrawArc( ToMap( camera.ViewTarget ), 22, 0, Mathf.Tau, 32, Colors.White, 4, true );
		}

		public override void _GuiInput( InputEvent ev )
		{
			if ( _live )
			{
				Vector2? at = ev switch
				{
					InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press => press.Position,
					InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Left) != 0 => motion.Position,
					_ => null,
				};
				if ( at is not { } point || _area.Size.X <= 0 )
					return;
				AcceptEvent();
				var spot = ToGround( point );
				_map.LookAt( new Vector3( spot.X, 0, spot.Y ) );
				return;
			}
			if ( ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click )
				return;
			AcceptEvent();
			var ground = ToGround( click.Position );
			_map.Close();
			_map.LookAt( new Vector3( ground.X, 0, ground.Y ) );
		}
	}
}
