using Godot;

/// <summary>Debug-only rain/snow presentation using Theme Park Inc source textures.</summary>
public sealed partial class DebugPrecipitationSimulator : Node3D
{
	public enum Mode
	{
		None,
		Rain,
		Snow,
	}

	private const string RainTexturePath = "res://OGData/Data/generic/weather/Raindrop.tga";
	private const string SnowTexturePath = "res://OGData/Data/generic/weather/snow.tga";
	private GpuParticles3D? _particles;
	private Camera3D? _camera;
	private Mode _mode;

	public Mode CurrentMode => _mode;

	public override void _Ready()
	{
		Name = "DebugPrecipitationSimulator";
		_particles = new GpuParticles3D
		{
			Name = "DebugPrecipitationParticles",
			Amount = 900,
			Lifetime = 2.2f,
			VisibilityAabb = new Aabb( new Vector3( -24, -52, -24 ), new Vector3( 48, 58, 48 ) ),
			LocalCoords = false,
			Emitting = false,
		};
		AddChild( _particles );
	}

	public void SetMode( Mode mode, Camera3D camera )
	{
		_camera = camera;
		_mode = mode;
		if ( _particles == null )
			return;

		_particles.Emitting = mode != Mode.None;
		if ( mode == Mode.None )
			return;

		bool snow = mode == Mode.Snow;
		_particles.Amount = snow ? 520 : 1100;
		_particles.Lifetime = snow ? 4.0f : 1.25f;
		_particles.ProcessMaterial = CreateProcessMaterial( snow );
		_particles.DrawPass1 = CreateParticleMesh( snow );
	}

	public override void _Process( double delta )
	{
		if ( _camera == null || _mode == Mode.None )
			return;

		Vector3 forward = -_camera.GlobalTransform.Basis.Z;
		forward.Y = 0.0f;
		if ( forward.LengthSquared() < 0.001f )
			forward = Vector3.Forward;
		else
			forward = forward.Normalized();
		GlobalPosition = _camera.GlobalPosition + forward * 4.0f + Vector3.Up * 20.0f;
	}

	private static ParticleProcessMaterial CreateProcessMaterial( bool snow )
	{
		var material = new ParticleProcessMaterial
		{
			EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
			EmissionBoxExtents = new Vector3( 22.0f, 0.5f, 22.0f ),
			Direction = new Vector3( snow ? 0.12f : 0.03f, -1.0f, snow ? 0.08f : 0.02f ),
			Spread = snow ? 26.0f : 5.0f,
			Gravity = new Vector3( 0.0f, snow ? -3.5f : -27.0f, 0.0f ),
			InitialVelocityMin = snow ? 2.0f : 20.0f,
			InitialVelocityMax = snow ? 3.4f : 29.0f,
		};
		return material;
	}

	private static QuadMesh CreateParticleMesh( bool snow )
	{
		var texture = GD.Load<Texture2D>( snow ? SnowTexturePath : RainTexturePath );
		var material = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			AlbedoTexture = texture,
			BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
			NoDepthTest = true,
		};
		return new QuadMesh
		{
			Size = snow ? new Vector2( 0.45f, 0.45f ) : new Vector2( 0.07f, 1.15f ),
			Material = material,
		};
	}
}
