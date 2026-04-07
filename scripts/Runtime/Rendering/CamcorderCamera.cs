using Godot;

/// <summary>
/// Basic ground-based camera mode.
/// Keeps a world-space ground anchor and derives the actual camera transform
/// from eye height plus yaw/pitch. Input and mode switching can be layered on later.
/// </summary>
public partial class CamcorderCamera : Camera3D
{
	[Export] public float EyeHeight { get; set; } = 6.0f;
	[Export] public float MoveSpeed { get; set; } = 18.0f;
	[Export] public float PitchDegrees { get; set; } = -6.0f;

	private Vector3 _groundPosition = Vector3.Zero;
	private float _yaw;
	private bool _lastFogCurrentState;

	/// <summary>Ground-space anchor used by the camera. Y is treated as ground level.</summary>
	public Vector3 GroundPosition
	{
		get => _groundPosition;
		set
		{
			_groundPosition = value;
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
		_yaw = Rotation.Y;
		ApplyGroundTransform();
		ApplyFogState();
	}

	public override void _Process( double delta )
	{
		ApplyFogState();
	}

	/// <summary>
	/// Snap this camera to another camera's position while keeping it ground based.
	/// </summary>
	public void ActivateFrom( Camera3D source )
	{
		if ( source == null )
			return;

		var sourcePos = source.GlobalPosition;
		_groundPosition = new Vector3( sourcePos.X, 0f, sourcePos.Z );
		_yaw = source.GlobalRotation.Y;
		ApplyGroundTransform();
	}

	/// <summary>
	/// Move the camera across the ground plane in local forward/right space.
	/// X = strafe, Y = forward.
	/// </summary>
	public void MoveGround( Vector2 localMotion, float delta )
	{
		var forward = new Vector3( -Mathf.Sin( _yaw ), 0f, -Mathf.Cos( _yaw ) );
		var right = new Vector3( Mathf.Cos( _yaw ), 0f, -Mathf.Sin( _yaw ) );
		_groundPosition += ( right * localMotion.X + forward * localMotion.Y ) * MoveSpeed * delta;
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
		GlobalTransform = new Transform3D(
			Basis.Identity
				.Rotated( Vector3.Up, _yaw )
				.Rotated( Vector3.Right, Mathf.DegToRad( PitchDegrees ) ),
			origin );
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
}
