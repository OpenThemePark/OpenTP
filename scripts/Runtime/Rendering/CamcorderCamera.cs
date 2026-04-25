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
	private float _yaw;
	private bool _lastFogCurrentState;
	private bool _isActive = false;
	private LevelLoader? _terrainHeightSource;
	private bool _hasBounds;
	private Vector2 _boundsMin;
	private Vector2 _boundsMax;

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

			_isActive = value;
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
		_groundPosition = new Vector3( GlobalPosition.X, GlobalPosition.Y - EyeHeight, GlobalPosition.Z );
		ClampGroundPosition();
		UpdateGroundHeightFromTerrain();
		_yaw = Rotation.Y;
		ApplyGroundTransform();
		ApplyFogState();
	}

	public void SetParkBounds( Rect2 bounds )
	{
		_hasBounds = true;
		_boundsMin = bounds.Position;
		_boundsMax = bounds.End;
		ClampGroundPosition();
		UpdateGroundHeightFromTerrain();
		ApplyGroundTransform();
	}

	public void SetTerrainHeightSource( LevelLoader loader )
	{
		_terrainHeightSource = loader;
		UpdateGroundHeightFromTerrain();
		ApplyGroundTransform();
	}

	public override void _Process( double delta )
	{
		ApplyFogState();

		// Handle input only when this camera is active
		if ( !_isActive )
			return;

		// Check for escape to exit
		if ( Input.IsActionJustPressed( "ui_cancel" ) )
		{
			_isActive = false;
			EmitSignal( SignalName.CamcorderExited );
			return;
		}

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
			MoveGround( motion, (float)delta, isRunning ? RunSpeedMultiplier : 1f );
		}
	}

	public override void _Input( InputEvent ev )
	{
		if ( !_isActive )
			return;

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
		_groundPosition += ( right * localMotion.X + forward * localMotion.Y ) * MoveSpeed * speedMultiplier * delta;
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

	private void ApplyGroundTransform()
	{
		var origin = new Vector3( _groundPosition.X, _groundPosition.Y + EyeHeight, _groundPosition.Z );
		GlobalPosition = origin;
		GlobalRotation = new Vector3( Mathf.DegToRad( PitchDegrees ), _yaw, 0f );
	}

	private void ClampGroundPosition()
	{
		if ( !_hasBounds )
			return;

		_groundPosition.X = Mathf.Clamp( _groundPosition.X, _boundsMin.X, _boundsMax.X );
		_groundPosition.Z = Mathf.Clamp( _groundPosition.Z, _boundsMin.Y, _boundsMax.Y );
	}

	private void UpdateGroundHeightFromTerrain()
	{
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
