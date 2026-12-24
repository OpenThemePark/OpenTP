using Godot;
using System;

/// <summary>
/// Drawing an employee's patrol area: two clicks give opposite corners (Game.exe:0062c490);
/// Escape or the right button leaves the area as it was.
/// </summary>
public partial class ParkCursorController
{
	public void BeginPatrolArea( StaffMember member )
	{
		SetTool( TerrainCursorTool.Pointer );
		if ( _context.Loader.Staff is not { } staff )
			return;
		GetNodeOrNull( "PatrolEditor" )?.Free();
		AddChild( new PatrolEditor( this, staff, member ) { Name = "PatrolEditor" } );
	}

	// A child of the controller, so that it gets the clicks first.
	private sealed partial class PatrolEditor : Node3D
	{
		private readonly ParkCursorController _controller;
		private readonly ParkStaff _staff;
		private readonly StaffMember _member;
		private readonly Action _cancel;
		private readonly ImmediateMesh _mesh = new();
		private Vector2I? _first;
		private Rect2I? _drawn;

		public PatrolEditor( ParkCursorController controller, ParkStaff staff, StaffMember member )
		{
			_controller = controller;
			_staff = staff;
			_member = member;
			_cancel = QueueFree;
		}

		public override void _Ready()
		{
			UiWindowStack.Push( _cancel, blocksCamera: false );
			AddChild( new MeshInstance3D
			{
				Mesh = _mesh,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				MaterialOverride = new StandardMaterial3D
				{
					ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
					Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
					AlbedoColor = new Color( 1f, 0.85f, 0.1f, 0.45f ),
					CullMode = BaseMaterial3D.CullModeEnum.Disabled,
					NoDepthTest = true,
				},
			} );
			var layer = new CanvasLayer { Layer = 26 };
			AddChild( layer );
			var hint = new Label
			{
				Text = $"{UiText.Line( 107 )} : {_member.Name.Replace( '\n', ' ' )}\n" + (GameOptions.Language == GameLanguage.French
					? "Cliquez deux coins opposés. Échap annule." : "Click two opposite corners. Escape cancels."),
				HorizontalAlignment = HorizontalAlignment.Center,
				Position = new Vector2( 560, 24 ),
				Size = new Vector2( 800, 80 ),
				MouseFilter = Control.MouseFilterEnum.Ignore,
			};
			hint.AddThemeFontSizeOverride( "font_size", 28 );
			hint.AddThemeColorOverride( "font_outline_color", Colors.Black );
			hint.AddThemeConstantOverride( "outline_size", 8 );
			layer.AddChild( hint );
			Draw( _staff.PatrolOf( _member.EntityId ) );
		}

		public override void _ExitTree() => UiWindowStack.Remove( _cancel );

		public override void _Process( double delta )
		{
			// Fired, or the park reloaded.
			if ( _controller._context.Loader.Staff != _staff || !IsInstanceValid( _member.Node ) )
			{
				QueueFree();
				return;
			}

			if ( _controller.TryGetHoveredTile( out var tile, out _ ) )
				Draw( Between( _first ?? tile, tile ) );
		}

		public override void _UnhandledInput( InputEvent ev )
		{
			if ( ev is InputEventKey { Pressed: true, Keycode: Key.Escape } ||
				 ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } )
			{
				GetViewport().SetInputAsHandled();
				QueueFree();
				return;
			}

			if ( ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } ||
				 !_controller.TryGetHoveredTile( out var tile, out _ ) )
				return;
			GetViewport().SetInputAsHandled();
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
			if ( _first is not { } first )
			{
				_first = tile;
				return;
			}

			_staff.SetPatrol( _member.EntityId, Between( first, tile ) );
			QueueFree();
		}

		private static Rect2I Between( Vector2I a, Vector2I b )
		{
			var low = new Vector2I( Math.Min( a.X, b.X ), Math.Min( a.Y, b.Y ) );
			var high = new Vector2I( Math.Max( a.X, b.X ), Math.Max( a.Y, b.Y ) );
			return new Rect2I( low, high - low + Vector2I.One );
		}

		/// <summary>The tiles along the border of the rectangle.</summary>
		private void Draw( Rect2I? area )
		{
			if ( area == _drawn )
				return;
			_drawn = area;
			_mesh.ClearSurfaces();
			if ( area is not { } rect )
				return;
			_mesh.SurfaceBegin( Mesh.PrimitiveType.Triangles );
			const float Half = TileGrid.TileWorldSize * 0.45f;
			for ( int x = rect.Position.X; x < rect.End.X; x++ )
			for ( int y = rect.Position.Y; y < rect.End.Y; y++ )
			{
				if ( x != rect.Position.X && x != rect.End.X - 1 && y != rect.Position.Y && y != rect.End.Y - 1 )
					continue;
				var c = _controller._context.Loader.MapTileCentre( new Vector2I( x, y ) ) + Vector3.Up * 0.6f;
				Vector3 a = c + new Vector3( -Half, 0, -Half ), b = c + new Vector3( Half, 0, -Half ),
					d = c + new Vector3( -Half, 0, Half ), e = c + new Vector3( Half, 0, Half );
				foreach ( var vertex in new[] { a, b, e, a, e, d } )
					_mesh.SurfaceAddVertex( vertex );
			}
			_mesh.SurfaceEnd();
		}
	}
}
