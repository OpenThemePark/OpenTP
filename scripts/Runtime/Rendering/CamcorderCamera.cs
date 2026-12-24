using Godot;
using System;

/// <summary>
/// Basic ground-based camera mode.
/// Keeps a world-space ground anchor and derives the actual camera transform
/// from eye height plus yaw/pitch. Input and mode switching can be layered on later.
/// </summary>
public partial class CamcorderCamera : Camera3D
{
	[Export] public float EyeHeight { get; set; } = 6.0f;
	[Export] public float MoveSpeed { get; set; } = 18.0f;
	[Export] public float RunSpeedMultiplier { get; set; } = 2.0f;
	[Export] public float PitchDegrees { get; set; } = -6.0f;
	[Export] public float MouseSensitivity { get; set; } = 0.12f;
	[Export] public float MinPitchDegrees { get; set; } = -85.0f;
	[Export] public float MaxPitchDegrees { get; set; } = 85.0f;

	private Vector3 _groundPosition = Vector3.Zero;
	private readonly CamcorderFootsteps _footsteps = new();
	private float _yaw;
	private bool _lastFogCurrentState;
	private bool _isActive = false;
	private LevelLoader? _terrainHeightSource;
	private StaticBody3D? _solids;

	// Its own physics layer, so nothing else ever sees the walls.
	private const uint SolidLayer = 1u << 19;
	private const float BodyRadius = 2.2f;
	// Knee and chest height: below that is ground clutter, above it the eye.
	private static readonly float[] ProbeHeights = { 2.0f, 4.5f };

	/// <summary>Fired when the camcorder exits (Escape pressed or deactivated).</summary>
	[Signal]
	public delegate void CamcorderExitedEventHandler();

	/// <summary>Gets whether this camera is the active input handler.</summary>
	public bool IsActive
	{
		get => _isActive;
		set
		{
			if ( _isActive == value )
				return;

			_footsteps.Reset();
			_isActive = value;
			if ( _isActive )
				BuildSolids();
			else
				DropSolids();
			Input.MouseMode = _isActive
				? Input.MouseModeEnum.Captured
				: Input.MouseModeEnum.Visible;
		}
	}

	/// <summary>Ground-space anchor used by the camera. Y is treated as ground level.</summary>
	public Vector3 GroundPosition
	{
		get => _groundPosition;
		set
		{
			_groundPosition = value;
			ClampGroundPosition();
			UpdateGroundHeightFromTerrain();
			ApplyGroundTransform();
		}
	}

	/// <summary>Yaw in radians around the world up axis.</summary>
	public float Yaw
	{
		get => _yaw;
		set
		{
			_yaw = value;
			ApplyGroundTransform();
		}
	}

	public override void _Ready()
	{
		CullMask &= ~LevelLoader.ParkViewLayer;
		_groundPosition = new Vector3( GlobalPosition.X, GlobalPosition.Y - EyeHeight, GlobalPosition.Z );
		ClampGroundPosition();
		UpdateGroundHeightFromTerrain();
		_yaw = Rotation.Y;
		ApplyGroundTransform();
		ApplyFogState();
	}

	public void SetTerrainHeightSource( LevelLoader loader )
	{
		_terrainHeightSource = loader;
		ClampGroundPosition();
		UpdateGroundHeightFromTerrain();
		ApplyGroundTransform();
	}

	public override void _Process( double delta )
	{
		ApplyFogState();

		// Handle input only when this camera is active
		if ( !_isActive )
			return;

		LookWithStick( (float)delta );

		// Handle movement input (Arrow keys or ZQSD for AZERTY keyboards)
		var motion = Vector2.Zero;

		// Forward/Backward (Up/Down arrows or Z/S)
		if ( Input.IsActionPressed( "ui_up" ) || Input.IsKeyPressed( Key.Z ) )
			motion.Y += 1f;
		if ( Input.IsActionPressed( "ui_down" ) || Input.IsKeyPressed( Key.S ) )
			motion.Y -= 1f;

		// Left/Right (Left/Right arrows or Q/D)
		if ( Input.IsActionPressed( "ui_left" ) || Input.IsKeyPressed( Key.Q ) )
			motion.X -= 1f;
		if ( Input.IsActionPressed( "ui_right" ) || Input.IsKeyPressed( Key.D ) )
			motion.X += 1f;

		if ( motion.LengthSquared() > 0 )
		{
			motion = motion.Normalized();
			bool isRunning = Input.IsKeyPressed( Key.Shift );
			var before = _groundPosition;
			MoveGround( motion, (float)delta, isRunning ? RunSpeedMultiplier : 1f );
			if ( Current && _terrainHeightSource != null )
			{
				var moved = _groundPosition - before;
				_footsteps.Advance( this, _terrainHeightSource, new Vector2( moved.X, moved.Z ).Length(), isRunning );
			}
		}
	}

	// The pad's right stick turns the head. Walking already comes through the ui_ actions.
	private void LookWithStick( float delta )
	{
		foreach ( int pad in GamepadControls.Pads )
		{
			var stick = new Vector2( Input.GetJoyAxis( pad, JoyAxis.RightX ), Input.GetJoyAxis( pad, JoyAxis.RightY ) );
			if ( stick.Length() < 0.2f )
				continue;
			const float degreesPerSecond = 130f;
			_yaw -= Mathf.DegToRad( stick.X * degreesPerSecond * delta );
			PitchDegrees = Mathf.Clamp( PitchDegrees - stick.Y * degreesPerSecond * delta, MinPitchDegrees, MaxPitchDegrees );
			ApplyGroundTransform();
		}
	}

	public override void _Input( InputEvent ev )
	{
		if ( !_isActive )
			return;

		// Taken here, ahead of the pause menu, which would otherwise open and leave the view stuck.
		if ( ev.IsActionPressed( "ui_cancel" ) )
		{
			IsActive = false;
			EmitSignal( SignalName.CamcorderExited );
			GetViewport().SetInputAsHandled();
			return;
		}

		if ( ev is not InputEventMouseMotion motion )
			return;

		const float degreesPerPixel = 1.0f;
		_yaw -= Mathf.DegToRad( (float)motion.Relative.X * MouseSensitivity * degreesPerPixel );
		PitchDegrees = Mathf.Clamp(
			PitchDegrees - (float)motion.Relative.Y * MouseSensitivity * degreesPerPixel,
			MinPitchDegrees,
			MaxPitchDegrees );
		ApplyGroundTransform();
	}

	/// <summary>
	/// Snap this camera to another camera's position while keeping it ground based.
	/// </summary>
	public void ActivateFrom( Camera3D source )
	{
		if ( source == null )
			return;

		var sourcePos = source.GlobalPosition;
		_groundPosition = new Vector3( sourcePos.X, sourcePos.Y - EyeHeight, sourcePos.Z );
		ClampGroundPosition();
		UpdateGroundHeightFromTerrain();
		_yaw = source.GlobalRotation.Y;
		ApplyGroundTransform();
	}

	/// <summary>
	/// Move the camera across the ground plane in local forward/right space.
	/// X = strafe, Y = forward.
	/// </summary>
	public void MoveGround( Vector2 localMotion, float delta, float speedMultiplier = 1f )
	{
		var forward = -GlobalTransform.Basis.Z;
		var right = GlobalTransform.Basis.X;
		forward.Y = 0f;
		right.Y = 0f;
		if ( forward.LengthSquared() > 0.000001f )
			forward = forward.Normalized();
		if ( right.LengthSquared() > 0.000001f )
			right = right.Normalized();
		_groundPosition += KeepDry( Slide( ( right * localMotion.X + forward * localMotion.Y ) * MoveSpeed * speedMultiplier * delta ) );
		ClampGroundPosition();
		UpdateGroundHeightFromTerrain();
		ApplyGroundTransform();
	}

	/// <summary>
	/// Rotate to face a point on the ground plane.
	/// </summary>
	public void LookToward( Vector3 worldPoint )
	{
		var delta = worldPoint - _groundPosition;
		delta.Y = 0f;
		if ( delta.LengthSquared() <= 0.000001f )
			return;

		_yaw = Mathf.Atan2( -delta.X, -delta.Z );
		ApplyGroundTransform();
	}

	// Rivers, lakes and walls stop the walker unless an opened bridge crosses them.
	private Vector3 KeepDry( Vector3 step )
	{
		// Already in one (the view was opened there): let the walker out.
		if ( _terrainHeightSource == null || !_terrainHeightSource.CanWalkAt( _groundPosition ) )
			return step;

		foreach ( var move in new[] { step, new Vector3( step.X, 0f, 0f ), new Vector3( 0f, 0f, step.Z ) } )
			if ( move.LengthSquared() > 0.000001f &&
				 _terrainHeightSource.CanWalkAt( _groundPosition + move + move.Normalized() * BodyRadius ) )
				return move;

		return Vector3.Zero;
	}

	// The park as it stands when the view opens: every visible mesh, baked into one static body.
	private void BuildSolids()
	{
		DropSolids();
		if ( _terrainHeightSource == null || !GodotObject.IsInstanceValid( _terrainHeightSource ) )
			return;

		var faces = new System.Collections.Generic.List<Vector3>();
		foreach ( var node in _terrainHeightSource.FindChildren( "*", nameof( MeshInstance3D ), true, false ) )
		{
			if ( node is not MeshInstance3D { Mesh: not null } mesh || !mesh.IsVisibleInTree() ||
				 mesh.HasMeta( "dbg_ignore_interactor" ) )
				continue;
			var transform = mesh.GlobalTransform;
			foreach ( var vertex in mesh.Mesh.GetFaces() )
				faces.Add( transform * vertex );
		}

		if ( faces.Count == 0 )
			return;

		_solids = new StaticBody3D { Name = "camcorder_solids", CollisionLayer = SolidLayer, CollisionMask = 0, TopLevel = true };
		var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
		shape.SetFaces( faces.ToArray() );
		_solids.AddChild( new CollisionShape3D { Shape = shape } );
		AddChild( _solids );
	}

	private void DropSolids()
	{
		_solids?.QueueFree();
		_solids = null;
	}

	// Stops a step at walls and slides along them. Ground, floors and water are walked over.
	private Vector3 Slide( Vector3 step )
	{
		for ( int pass = 0; pass < 3; pass++ )
		{
			if ( step.LengthSquared() < 0.000001f || !TryHitWall( step, out var normal ) )
				return step;
			float into = step.Dot( normal );
			if ( into >= 0f )
				break;
			step -= normal * into;
		}
		return Vector3.Zero;
	}

	// The wall a body of BodyRadius would run into along this step, as its flat normal towards the walker.
	private bool TryHitWall( Vector3 step, out Vector3 normal )
	{
		normal = default;
		var direction = step.Normalized();
		var reach = step + direction * BodyRadius;
		var side = direction.Cross( Vector3.Up ) * BodyRadius * 0.7f;
		var space = GetWorld3D().DirectSpaceState;
		float nearest = float.MaxValue;

		foreach ( float height in ProbeHeights )
		foreach ( var offset in new[] { Vector3.Zero, side, -side } )
		{
			var from = _groundPosition + Vector3.Up * height + offset;
			var hit = space.IntersectRay( PhysicsRayQueryParameters3D.Create( from, from + reach, SolidLayer ) );
			if ( hit.Count == 0 )
				continue;
			var surface = (Vector3)hit["normal"];
			float distance = from.DistanceSquaredTo( (Vector3)hit["position"] );
			if ( Mathf.Abs( surface.Y ) > 0.7f || distance >= nearest )
				continue;
			var flat = new Vector3( surface.X, 0f, surface.Z ).Normalized();
			normal = flat.Dot( direction ) > 0f ? -flat : flat;
			nearest = distance;
		}

		return nearest < float.MaxValue;
	}

	private void ApplyGroundTransform()
	{
		var origin = new Vector3( _groundPosition.X, _groundPosition.Y + EyeHeight, _groundPosition.Z );
		GlobalPosition = origin;
		GlobalRotation = new Vector3( Mathf.DegToRad( PitchDegrees ), _yaw, 0f );
	}

	private void ClampGroundPosition()
	{
		// The camera survives menu and park reloads. Always use the current terrain.
		if ( _terrainHeightSource == null )
			return;

		var bounds = _terrainHeightSource.ParkWorldBounds;
		if ( !bounds.HasArea() )
			return;
		_groundPosition.X = Mathf.Clamp( _groundPosition.X, bounds.Position.X, bounds.End.X );
		_groundPosition.Z = Mathf.Clamp( _groundPosition.Z, bounds.Position.Y, bounds.End.Y );
	}

	private void UpdateGroundHeightFromTerrain()
	{
		// On a bridge the floor is the deck, not the river bed below it.
		if ( _solids != null && _terrainHeightSource != null &&
			 _terrainHeightSource.IsOpenDeck( _terrainHeightSource.MapTileAt( _groundPosition ) ) )
		{
			var from = _groundPosition + Vector3.Up * 4f;
			var hit = GetWorld3D().DirectSpaceState.IntersectRay(
				PhysicsRayQueryParameters3D.Create( from, from + Vector3.Down * 30f, SolidLayer ) );
			if ( hit.Count > 0 && Mathf.Abs( ( (Vector3)hit["normal"] ).Y ) > 0.7f )
				_groundPosition.Y = ( (Vector3)hit["position"] ).Y;
			return;
		}

		if ( _terrainHeightSource != null &&
			 GodotObject.IsInstanceValid( _terrainHeightSource ) &&
			 _terrainHeightSource.TryGetTerrainHeightAtWorldXZ( _groundPosition.X, _groundPosition.Z, out float terrainY ) )
		{
			_groundPosition.Y = terrainY;
			return;
		}

		_groundPosition.Y = 0f;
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
			env.FogEnabled = true;
	}

	public override void _ExitTree()
	{
		if ( Input.MouseMode == Input.MouseModeEnum.Captured )
			Input.MouseMode = Input.MouseModeEnum.Visible;
	}
}
