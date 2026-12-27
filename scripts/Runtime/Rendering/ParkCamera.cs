using Godot;
using System.Linq;

/// <summary>
/// Two modes:
///
///   Park (default) — top-down isometric view.
///     Scroll / Arrow Up-Down : zoom in / out
///     WASD                   : pan (speed scales with zoom)
///     Edge scroll            : pan when cursor within EdgeZonePx of screen border
///     Q / E                  : continuous orbit-rotate (deg/s)
///     Arrow Left / Right     : snap-rotate 90° (animated)
///     RMB drag               : grab-and-drag pan
///
///   Free (press C) — free-fly, mouse captured.
///     WASD / Q / E : translate    Mouse : look    Scroll : speed
///
/// </summary>
public partial class ParkCamera : Camera3D
{
	// ── Exports ───────────────────────────────────────────────────────────────

	[Export] public float ZoomSensitivity   { get; set; } = 0.5f;
	[Export] public float ArrowZoomStep     { get; set; } = 1.0f;
	[Export] public float RotateSpeedDeg    { get; set; } = 90f;  // deg/s while Q/E held
	[Export] public float EdgeZonePx        { get; set; } = 20f;  // pixels from screen edge
	[Export] public float EdgeScrollSpeed   { get; set; } = 0.45f; // base fraction of WASD speed
	[Export] public float EdgeScrollMaxBoost { get; set; } = 2.4f; // extra multiplier near the border

	// ── Park cam constants ────────────────────────────────────────────────────

	private const int SouthPanMarginTiles = 4;
	private const float ZoomMin    = 1f;
	// Stop short of the full scale, so height and pan speed keep their existing steps.
	private const float ZoomScaleMax = 10f;
	private const float ZoomMax    = ZoomScaleMax - 3f;
	private const float HeightMin  = 40f;
	private const float HeightMax  = 190f;
	private const float PitchClose = -45f;   // degrees below horizontal (zoomed in)
	private const float PitchFar   = -90f;   // degrees below horizontal (zoomed out / top-down)

	// ── Park cam state ────────────────────────────────────────────────────────

	private float   _zoom        = 5f;
	private float   _smoothZoom  = 5f;
	private float   _orbitYaw    = 0f;   // current target yaw (radians)
	private float   _smoothYaw   = 0f;
	private Vector3 _target      = Vector3.Zero;
	private Vector3 _smoothTarget;
	private LevelLoader? _terrainHeightSource;
	private bool    _panning;

	// Park XZ bounds
	private bool    _hasBounds;
	private Vector2 _boundsMin;
	private Vector2 _boundsMax;

	// ── Free cam state ────────────────────────────────────────────────────────

	private bool  _freeCam;

	/// <summary>True while the free camera (C) is on.</summary>
	public bool IsFreeCam => _freeCam;
	private float _freePitch;
	private float _freeYaw;
	private float _freeMoveSpeed = 40f;
	private bool _lastFogCurrentState;

	// ─────────────────────────────────────────────────────────────────────────

	public void SetParkBounds( Rect2 bounds, Vector2 entrance )
	{
		_padPitch = null;
		_movingByStick = false;
		_hasBounds = true;
		_boundsMin = bounds.Position;
		_boundsMax = bounds.End;

		_target = entrance.X >= 0f
			? new Vector3( entrance.X, 0f, entrance.Y )
			: new Vector3( ( _boundsMin.X + _boundsMax.X ) * 0.5f, 0f,
						   ( _boundsMin.Y + _boundsMax.Y ) * 0.5f );

		UpdateTargetHeightFromTerrain();
		_smoothTarget = _target;
		ApplyParkTransform();
	}

	public void SetTerrainHeightSource( LevelLoader loader )
	{
		_terrainHeightSource = loader;
		UpdateTargetHeightFromTerrain();
		_smoothTarget.Y = _target.Y;
		if ( IsInsideTree() )
			ApplyParkTransform();
	}

	/// <summary>Smoothly pan the camera to look at <paramref name="worldPos"/>.</summary>
	public void FocusOn( Vector3 worldPos )
	{
		_target = new Vector3( worldPos.X, 0f, worldPos.Z );
		UpdateTargetHeightFromTerrain();
		if ( _zoom > 2.5f ) _zoom = 2.5f;
	}

	public float OrbitYaw => _orbitYaw;
	/// <summary>The ground point the park view looks at.</summary>
	public Vector3 ViewTarget => _target;

	private Transform3D? _heldView;

	/// <summary>Holds a fixed viewpoint, without input, until released. The park view is kept.</summary>
	public void HoldView( Vector3 from, Vector3 at )
	{
		_heldView = new Transform3D( Basis.LookingAt( at - from ), from );
		_panning = false;
	}

	public void ReleaseView() => _heldView = null;

	/// <summary>Smoothly turn to a yaw, optionally looking at a point, at the current zoom.</summary>
	public void TurnTo( float yawRadians, Vector3? worldPos = null )
	{
		_orbitYaw = yawRadians;
		if ( worldPos is not { } point )
			return;
		_target = new Vector3( point.X, 0f, point.Z );
		UpdateTargetHeightFromTerrain();
		ClampTarget();
	}

	public void RotateLeft90()
		=> _orbitYaw = SnapYaw( _orbitYaw ) + Mathf.Pi / 2f;

	public void RotateRight90()
		=> _orbitYaw = SnapYaw( _orbitYaw ) - Mathf.Pi / 2f;

	public void ZoomInStep()
		=> _zoom = Mathf.Clamp( _zoom - ArrowZoomStep, ZoomMin, ZoomMax );

	public void ZoomOutStep()
		=> _zoom = Mathf.Clamp( _zoom + ArrowZoomStep, ZoomMin, ZoomMax );

	public void ResetNorth()
		=> _orbitYaw = 0f;

	public ParkCameraViewState CaptureViewState()
	{
		return new ParkCameraViewState( _target, _orbitYaw, _zoom );
	}

	public void RestoreViewState( ParkCameraViewState viewState )
	{
		_orbitYaw = viewState.OrbitYaw;
		_zoom = Mathf.Clamp( viewState.Zoom, ZoomMin, ZoomMax );
		_target = new Vector3( viewState.Target.X, 0f, viewState.Target.Z );
		UpdateTargetHeightFromTerrain();
		ClampTarget();
	}

	public void SetShowcaseView( Vector3 worldPos, float yawRadians, float zoom, Vector2 planarOffset )
	{
		_orbitYaw = yawRadians;
		_zoom = Mathf.Clamp( zoom, ZoomMin, ZoomMax );
		_target = new Vector3( worldPos.X + planarOffset.X, 0f, worldPos.Z + planarOffset.Y );
		UpdateTargetHeightFromTerrain();
		ClampTarget();
	}

	private void ClampTarget()
	{
		if ( !_hasBounds ) return;
		_target.X = Mathf.Clamp( _target.X, _boundsMin.X, _boundsMax.X );
		float southLimit = _boundsMax.Y + SouthPanMarginTiles * TileGrid.TileWorldSize;
		_target.Z = Mathf.Clamp( _target.Z, _boundsMin.Y, southLimit );
	}

	public override void _Ready()
	{
		GameOptions.EnsureLoaded();
		CullMask &= ~LevelLoader.ParkViewLayer;
		_smoothTarget = _target;
		_smoothZoom   = _zoom;
		ApplyParkTransform();
		ApplyFogState();
	}

	// Two fingers: drag to pan, pinch to zoom, twist to turn.
	private readonly System.Collections.Generic.Dictionary<int, Vector2> _fingers = new();

	private void TrackTouch( InputEvent ev )
	{
		if ( ev is InputEventScreenTouch touch )
		{
			if ( touch.Pressed ) _fingers[touch.Index] = touch.Position;
			else _fingers.Remove( touch.Index );
		}
		if ( ev is not InputEventScreenDrag drag || !_fingers.ContainsKey( drag.Index ) )
			return;

		var before = _fingers[drag.Index];
		_fingers[drag.Index] = drag.Position;
		if ( _fingers.Count != 2 || _heldView != null || !Current || MenuOpen() )
			return;

		var other = _fingers.First( finger => finger.Key != drag.Index ).Value;
		Pan( (drag.Position - before) / 2f );
		float was = before.DistanceTo( other ), now = drag.Position.DistanceTo( other );
		if ( was > 1f && now > 1f )
		{
			_zoom = Mathf.Clamp( _zoom * was / now, ZoomMin, ZoomMax );
			_orbitYaw += (drag.Position - other).Angle() - (before - other).Angle();
		}
	}

	/// <summary>Moves the view by one tile towards a screen direction, onto a tile centre.</summary>
	public void StepTile( Vector2I direction, float size, Vector2 tileOffset )
	{
		var wanted = RightDir( _orbitYaw ) * direction.X - FwdDir( _orbitYaw ) * direction.Y;
		var step = Mathf.Abs( wanted.X ) > Mathf.Abs( wanted.Z )
			? new Vector2( Mathf.Sign( wanted.X ) * size, 0 ) : new Vector2( 0, Mathf.Sign( wanted.Z ) * size );
		float Snap( float value, float offset ) => Mathf.Round( (value - offset) / size ) * size + offset;
		_target.X = Snap( _target.X, tileOffset.X ) + step.X;
		_target.Z = Snap( _target.Z, tileOffset.Y ) + step.Y;
		ClampTarget();
		UpdateTargetHeightFromTerrain();
	}

	private void Pan( Vector2 pixels )
	{
		float scale = Mathf.Lerp( 0.5f, 0.6f, ZoomFraction );
		_target -= RightDir( _smoothYaw ) * pixels.X * scale;
		_target += FwdDir( _smoothYaw ) * pixels.Y * scale;
		_target.Y = 0f;
		ClampTarget();
	}

	private float? _padPitch;
	private bool _movingByStick;
	private bool _turnHeld; // one quarter turn for each push of the right stick

	// Use the terrain's actual grid origin, including parks with an offset.
	private void SnapAfterPan()
	{
		if ( GetParent().GetNodeOrNull<LevelLoader>( "LevelLoader" ) is not {} level ||
			!level.TerrainRuntime.TryProjectMouseToTerrainTileWorld( this, GetViewport().GetVisibleRect().GetCenter(), out _, out var tile ) ) return;
		float size = TileGrid.TileWorldSize;
		_target.X = tile.X + Mathf.Round( (_target.X - tile.X) / size ) * size;
		_target.Z = tile.Z + Mathf.Round( (_target.Z - tile.Z) / size ) * size;
	}

	private void ReadSticks( float speed, float delta )
	{
		if ( !GamepadControls.GridActive ) { _movingByStick = false; return; }
		bool moving = false;
		foreach ( int pad in GamepadControls.Pads )
		{
			var move = new Vector2( Input.GetJoyAxis( pad, JoyAxis.LeftX ), Input.GetJoyAxis( pad, JoyAxis.LeftY ) ).LimitLength();
			if ( move.Length() > 0.25f )
			{
				moving = true;
				_target += (RightDir( _smoothYaw ) * move.X - FwdDir( _smoothYaw ) * move.Y) * speed;
			}
			float turn = Input.GetJoyAxis( pad, JoyAxis.RightX );
			if ( GameOptions.RotationMode == CameraRotationMode.Smooth )
			{
				if ( Mathf.Abs( turn ) > 0.2f )
					_orbitYaw -= turn * Mathf.DegToRad( RotateSpeedDeg ) * delta;
			}
			else if ( Mathf.Abs( turn ) < 0.3f )
				_turnHeld = false;
			else if ( Mathf.Abs( turn ) > 0.7f && !_turnHeld )
			{
				_turnHeld = true;
				if ( turn > 0 ) RotateRight90();
				else RotateLeft90();
			}
			if ( GameOptions.RotationMode == CameraRotationMode.Smooth )
			{
				float shoulders = (Input.IsJoyButtonPressed( pad, JoyButton.LeftShoulder ) ? 1 : 0) -
					(Input.IsJoyButtonPressed( pad, JoyButton.RightShoulder ) ? 1 : 0);
				_orbitYaw += shoulders * Mathf.DegToRad( RotateSpeedDeg ) * delta;
			}
			float zoom = Input.GetJoyAxis( pad, JoyAxis.TriggerRight ) - Input.GetJoyAxis( pad, JoyAxis.TriggerLeft );
			float tilt = Input.GetJoyAxis( pad, JoyAxis.RightY );
			if ( Mathf.Abs( tilt ) > 0.2f )
			{
				float pitch = _padPitch ?? DefaultPitch();
				_padPitch = Mathf.Clamp( pitch + tilt * 55f * delta, PitchFar, PitchClose );
			}
			if ( Mathf.Abs( zoom ) > 0.1f )
				_zoom = Mathf.Clamp( _zoom + zoom * 5f * delta, ZoomMin, ZoomMax );
		}
		if ( _movingByStick && !moving ) SnapAfterPan();
		_movingByStick = moving;
	}

	public override void _Input( InputEvent ev )
	{
		TrackTouch( ev );

		if ( _heldView != null || !Current || MenuOpen() ||
		     ( ev is InputEventMouse && PointerOverUi() ) )
		{
			_panning = false;
			return;
		}

		// ── C: toggle mode ────────────────────────────────────────────────────
		if ( ev is InputEventKey key && key.Pressed && !key.Echo )
		{
			// Not while another view (camcorder, cinematic) is on screen.
			if ( key.Keycode == Key.C && Current )
			{
				_freeCam = !_freeCam;
				if ( _freeCam )
				{
					_freeYaw = Rotation.Y; _freePitch = Rotation.X;
					_panning = false;
					Input.MouseMode = Input.MouseModeEnum.Captured;
				}
				else
				{
					Input.MouseMode = Input.MouseModeEnum.Visible;
				}
				return;
			}

			if ( !_freeCam )
			{
				if ( GameOptions.RotationMode == CameraRotationMode.Step90Degrees )
				{
					if ( key.Keycode == Key.A )
					{
						RotateLeft90();
						return;
					}
					if ( key.Keycode == Key.E )
					{
						RotateRight90();
						return;
					}
				}

				// Arrow Left / Right: snap-rotate 90°
				if ( key.Keycode == Key.Left )
				{
					RotateLeft90();
					return;
				}
				if ( key.Keycode == Key.Right )
				{
					RotateRight90();
					return;
				}
				// Arrow Up / Down: zoom
				if ( key.Keycode == Key.Up )
				{
					ZoomInStep();
					return;
				}
				if ( key.Keycode == Key.Down )
				{
					ZoomOutStep();
					return;
				}
			}
		}

		// ── Free cam input ────────────────────────────────────────────────────
		if ( _freeCam )
		{
			if ( ev is InputEventMouseButton fmb )
			{
				if ( fmb.ButtonIndex == MouseButton.WheelUp )   _freeMoveSpeed *= 1.2f;
				if ( fmb.ButtonIndex == MouseButton.WheelDown ) _freeMoveSpeed /= 1.2f;
			}
			if ( ev is InputEventMouseMotion fmm )
			{
				const float sens = 0.003f;
				_freeYaw   -= fmm.Relative.X * sens;
				_freePitch -= fmm.Relative.Y * sens;
				_freePitch  = Mathf.Clamp( _freePitch, -1.5f, 1.5f );
				Rotation    = new Vector3( _freePitch, _freeYaw, 0 );
			}
			return;
		}

		// ── Park cam mouse input ──────────────────────────────────────────────
		if ( ev is InputEventMouseButton mb )
		{
			if ( mb.ButtonIndex == MouseButton.Right && GameOptions.UsesRightMouseScrolling() )
			{
				_panning = mb.Pressed;
				if ( !_freeCam )
					Input.MouseMode = Input.MouseModeEnum.Visible;
			}
			else if ( mb.ButtonIndex == MouseButton.Right && !GameOptions.UsesRightMouseScrolling() )
			{
				_panning = false;
			}
			if ( mb.ButtonIndex == MouseButton.WheelUp )
				_zoom = Mathf.Clamp( _zoom - ZoomSensitivity, ZoomMin, ZoomMax );
		if ( mb.ButtonIndex == MouseButton.WheelDown )
				_zoom = Mathf.Clamp( _zoom + ZoomSensitivity, ZoomMin, ZoomMax );
		}

		if ( _panning && ev is InputEventMouseMotion mm )
			Pan( mm.Relative );
	}

	private bool MenuOpen()
	{
		return UiWindowStack.BlocksCamera || Window.GetFocusedWindow() is PopupMenu;
	}

	private bool PointerOverUi()
	{
		for ( var control = GetViewport().GuiGetHoveredControl(); control != null; control = control.GetParentControl() )
			if ( control.MouseFilter == Control.MouseFilterEnum.Stop )
				return true;
		return false;
	}

	public override void _Process( double delta )
	{
		ApplyFogState();

		if ( _heldView is { } held )
		{
			Transform = held;
			return;
		}

		if ( MenuOpen() )
		{
			_panning = false;
			return;
		}

		// ── Free cam process ──────────────────────────────────────────────────
		if ( _freeCam )
		{
			var dir = Vector3.Zero;
			if ( Input.IsKeyPressed( Key.W ) ) dir -= Transform.Basis.Z;
			if ( Input.IsKeyPressed( Key.S ) ) dir += Transform.Basis.Z;
			if ( Input.IsKeyPressed( Key.A ) ) dir -= Transform.Basis.X;
			if ( Input.IsKeyPressed( Key.D ) ) dir += Transform.Basis.X;
			if ( Input.IsKeyPressed( Key.Q ) ) dir -= Vector3.Up;
			if ( Input.IsKeyPressed( Key.E ) ) dir += Vector3.Up;
			if ( dir != Vector3.Zero )
				Position += dir.Normalized() * _freeMoveSpeed * (float)delta;
			return;
		}

		// ── Park cam process ──────────────────────────────────────────────────
		float t     = ZoomFraction;
		float speed = Mathf.Lerp( 160f, 500f, t ) * (float)delta;

		var fwdMove   = FwdDir( _smoothYaw );
		var rightMove = RightDir( _smoothYaw );

		// WASD pan
		if ( Input.IsKeyPressed( Key.Z ) ) _target += fwdMove   * speed;
		if ( Input.IsKeyPressed( Key.S ) ) _target -= fwdMove   * speed;
		if ( Input.IsKeyPressed( Key.Q ) ) _target -= rightMove * speed;
		if ( Input.IsKeyPressed( Key.D ) ) _target += rightMove * speed;

		// Q / E continuous orbit
		if ( GameOptions.RotationMode == CameraRotationMode.Smooth )
		{
			if ( Input.IsKeyPressed( Key.A ) )
				_orbitYaw -= Mathf.DegToRad( RotateSpeedDeg ) * (float)delta;
			if ( Input.IsKeyPressed( Key.E ) )
				_orbitYaw += Mathf.DegToRad( RotateSpeedDeg ) * (float)delta;
		}

		ReadSticks( speed, (float)delta );

		// Edge scroll: pan when cursor is within EdgeZonePx of the screen border.
		// Not on touch screens: the pointer stays where the last finger left.
		if ( GameOptions.UsesBorderScrolling() && !OS.HasFeature( "mobile" ) && !PointerOverUi() )
			EdgeScroll( speed * EdgeScrollSpeed, fwdMove, rightMove );

		ClampTarget();
		UpdateTargetHeightFromTerrain();

		// At a long frame (or high game speed), interpolating with a weight
		// above one overshoots. Above two, even a stationary target diverges.
		float viewWeight = Mathf.Min( 1f, (float)delta * 8f );
		float targetWeight = Mathf.Min( 1f, (float)delta * 10f );
		_smoothZoom   = Mathf.Lerp( _smoothZoom, _zoom, viewWeight );
		_smoothTarget = _smoothTarget.Lerp( _target, targetWeight );
		_smoothYaw    = Mathf.LerpAngle( _smoothYaw, _orbitYaw, viewWeight );

		ApplyParkTransform();
	}

	private void ApplyFogState()
	{
		if ( _lastFogCurrentState == Current )
			return;

		_lastFogCurrentState = Current;
		if ( !Current )
			return;

		var env = GetParent().GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" )?.Environment;
		if ( env != null )
			env.FogEnabled = false;
	}

	private void EdgeScroll( float speed, Vector3 fwd, Vector3 right )
	{
		var vp       = GetViewport();
		var mousePos = vp.GetMousePosition();
		var viewSize = vp.GetVisibleRect().Size;

		// Cursor must be inside the window
		if ( mousePos.X < 0 || mousePos.Y < 0 ||
			 mousePos.X > viewSize.X || mousePos.Y > viewSize.Y ) return;

		if ( EdgeZonePx <= 0f )
			return;

		float leftStrength = EdgeStrength( mousePos.X );
		float rightStrength = EdgeStrength( viewSize.X - mousePos.X );
		float topStrength = EdgeStrength( mousePos.Y );
		float bottomStrength = EdgeStrength( viewSize.Y - mousePos.Y );

		if ( mousePos.X < EdgeZonePx )
			_target -= right * speed * leftStrength;
		if ( mousePos.X > viewSize.X - EdgeZonePx )
			_target += right * speed * rightStrength;
		if ( mousePos.Y < EdgeZonePx )
			_target += fwd * speed * topStrength;
		if ( mousePos.Y > viewSize.Y - EdgeZonePx )
			_target -= fwd * speed * bottomStrength;
	}

	private float EdgeStrength( float distanceToEdge )
	{
		float proximity = Mathf.Clamp( 1f - ( distanceToEdge / EdgeZonePx ), 0f, 1f );
		float eased = proximity * proximity;
		return 1f + eased * EdgeScrollMaxBoost;
	}

	private void UpdateTargetHeightFromTerrain()
	{
		if ( _terrainHeightSource != null &&
			 GodotObject.IsInstanceValid( _terrainHeightSource ) &&
			 _terrainHeightSource.TryGetTerrainHeightAtWorldXZ( _target.X, _target.Z, out float terrainY ) )
		{
			_target.Y = terrainY;
			return;
		}

		_target.Y = 0f;
	}

	private float ZoomFraction => ( _smoothZoom - ZoomMin ) / ( ZoomScaleMax - ZoomMin );

	private float DefaultPitch() => Mathf.Lerp( PitchClose, PitchFar, Mathf.Clamp( ZoomFraction, 0f, 1f ) );

	private void ApplyParkTransform()
	{
		float zoomT    = ZoomFraction;
		float h        = Mathf.Lerp( HeightMin, HeightMax, zoomT );
		float pitchRad = Mathf.DegToRad( _padPitch ?? DefaultPitch() );
		float absPitch = Mathf.Abs( pitchRad );

		// Horizontal distance behind target (approaches 0 at top-down)
		float backDist = absPitch < Mathf.DegToRad( 89f )
			? h / Mathf.Tan( absPitch )
			: 0f;

		float sy = Mathf.Sin( _smoothYaw );
		float cy = Mathf.Cos( _smoothYaw );

		Position = new Vector3(
			_smoothTarget.X - sy * backDist,
			_smoothTarget.Y + h,
			_smoothTarget.Z + cy * backDist
		);

		// ── Manual basis to avoid LookAt gimbal-lock near top-down ───────────
		//
		// When pitch → -90°, the view direction approaches (0,-1,0), which is
		// anti-parallel to Vector3.Up. LookAt becomes degenerate. We compute
		// the basis explicitly from the known yaw and pitch instead.
		//
		// Camera -Z = view direction (position → target)
		// Camera  X = right (in horizontal plane, perpendicular to view)
		// Camera  Y = up = right × (-Z) ... wait that gives down.
		//
		// Godot Basis: columns are X(right), Y(up), Z(back = -look).
		// We want: camera -Z ≡ look direction.
		// So basis.Z = -look.

		var look = ( _smoothTarget - Position ).Normalized();

		Vector3 camRight;
		if ( absPitch > Mathf.DegToRad( 85f ) )
		{
			// Near top-down: derive right from yaw to stay stable
			camRight = new Vector3( cy, 0f, sy );
		}
		else
		{
			camRight = look.Cross( Vector3.Up ).Normalized();
		}

		var camUp   = camRight.Cross( look ).Normalized();
		var camBack = -look;

		Transform = new Transform3D( new Basis( camRight, camUp, camBack ), Position );
	}

	// ── Helpers ───────────────────────────────────────────────────────────────

	/// <summary>Round yaw to nearest 90° multiple (avoids half-step snap).</summary>
	private static float SnapYaw( float yaw )
	{
		float step = Mathf.Pi / 2f;
		return Mathf.Round( yaw / step ) * step;
	}

	private static Vector3 FwdDir( float yaw )
		=> new( Mathf.Sin( yaw ), 0f, -Mathf.Cos( yaw ) );

	private static Vector3 RightDir( float yaw )
		=> new( Mathf.Cos( yaw ), 0f, Mathf.Sin( yaw ) );
}

public readonly record struct ParkCameraViewState( Vector3 Target, float OrbitYaw, float Zoom );
