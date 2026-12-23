using Godot;

/// <summary>
/// Rain and snow of OpenTPI's own design: streaks along their fall, splashes on a flat
/// surface, soft flakes drifting in turbulence. Density and triggers stay with the caller.
/// </summary>
public sealed partial class PrecipitationEffect : Node3D
{
	public enum Mode
	{
		None,
		Rain,
		Snow,
	}

	private const string StreakShader = """
		shader_type spatial;
		render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;
		void fragment() {
			float across = 1.0 - abs(UV.x * 2.0 - 1.0);
			float along = smoothstep(0.0, 0.45, UV.y) * smoothstep(1.0, 0.85, UV.y);
			// A drop against the lens would read as a pole.
			float near = smoothstep(4.0, 16.0, -VERTEX.z);
			ALBEDO = vec3(0.78, 0.87, 1.0);
			ALPHA = across * along * near * 0.55;
		}
		""";

	private const string SplashShader = """
		shader_type spatial;
		render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;
		void fragment() {
			float r = length(UV * 2.0 - 1.0);
			float ring = smoothstep(0.55, 0.75, r) * smoothstep(1.0, 0.8, r);
			ALBEDO = vec3(0.85, 0.93, 1.0);
			ALPHA = ring * COLOR.a;
		}
		""";

	private const string FlakeShader = """
		shader_type spatial;
		render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;
		void fragment() {
			float r = length(UV * 2.0 - 1.0);
			ALBEDO = vec3(0.97, 0.98, 1.0);
			ALPHA = smoothstep(1.0, 0.35, r) * smoothstep(1.5, 6.0, -VERTEX.z) * 0.9;
		}
		""";

	private GpuParticles3D? _fall, _splashes;
	private Camera3D? _camera;
	private float _density = 1f;

	public Mode CurrentMode { get; private set; }

	/// <summary>World height of the water or ground the drops hit; none when null.</summary>
	public float? SplashHeight { get; set; }

	/// <summary>
	/// For a high camera looking down (a park): the volume stands over the ground looked at
	/// instead of just ahead of the camera.
	/// </summary>
	public bool OverGround { get; init; }

	public PrecipitationEffect() => Name = "Precipitation";

	public void SetDensity( float ratio )
	{
		_density = Mathf.Clamp( ratio, 0f, 1f );
		if ( _fall != null )
			_fall.AmountRatio = _density;
		if ( _splashes != null )
			_splashes.AmountRatio = _density;
	}

	public void SetMode( Mode mode, Camera3D camera )
	{
		_camera = camera;
		CurrentMode = mode;
		_fall?.QueueFree();
		_splashes?.QueueFree();
		_fall = _splashes = null;
		if ( mode == Mode.None )
			return;

		Follow();
		if ( mode == Mode.Rain )
		{
			_fall = Emitter( OverGround ? 16000 : 9000, 1.1, OverGround ? new Vector3( 120, 12, 100 ) : new Vector3( 55, 4, 55 ),
				Quad( OverGround ? new Vector2( 0.14f, 3.4f ) : new Vector2( 0.09f, 2.4f ), StreakShader ) );
			_fall.TransformAlign = GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity;
			var fall = (ParticleProcessMaterial)_fall.ProcessMaterial;
			fall.Direction = new Vector3( 0.12f, -1f, 0.05f );
			fall.Spread = 1.5f;
			fall.InitialVelocityMin = 55f;
			fall.InitialVelocityMax = 75f;
			fall.Gravity = Vector3.Zero;
			_splashes = Splashes();
		}
		else
		{
			_fall = Emitter( OverGround ? 14000 : 5000, 9.0, OverGround ? new Vector3( 130, 26, 110 ) : new Vector3( 45, 14, 45 ),
				Quad( OverGround ? new Vector2( 0.65f, 0.65f ) : new Vector2( 0.22f, 0.22f ), FlakeShader ) );
			_fall.TransformAlign = GpuParticles3D.TransformAlignEnum.ZBillboard;
			var fall = (ParticleProcessMaterial)_fall.ProcessMaterial;
			fall.Direction = new Vector3( 0.2f, -1f, 0.1f );
			fall.Spread = 25f;
			fall.InitialVelocityMin = 1.8f;
			fall.InitialVelocityMax = 3.6f;
			fall.Gravity = new Vector3( 0, -0.25f, 0 );
			fall.ScaleMin = 0.5f;
			fall.ScaleMax = 1.5f;
			fall.TurbulenceEnabled = true;
			fall.TurbulenceNoiseStrength = 1.2f;
			fall.TurbulenceNoiseScale = 2.5f;
			fall.TurbulenceInfluenceMin = 0.04f;
			fall.TurbulenceInfluenceMax = 0.12f;
		}
		SetDensity( _density );
		Follow();
	}

	public override void _Process( double delta ) => Follow();

	// The falling volume stays in front of the camera; drops themselves live in the world.
	private void Follow()
	{
		if ( _camera == null || !GodotObject.IsInstanceValid( _camera ) || !IsInsideTree() )
			return;
		var look = -_camera.GlobalTransform.Basis.Z;
		var forward = look with { Y = 0 };
		forward = forward.LengthSquared() < 0.001f ? Vector3.Forward : forward.Normalized();
		var ahead = _camera.GlobalPosition + forward * 40f;
		bool rain = CurrentMode == Mode.Rain;
		if ( OverGround )
		{
			float floor = SplashHeight ?? 0f;
			if ( look.Y < -0.05f )
				ahead = _camera.GlobalPosition + look * Mathf.Min( (_camera.GlobalPosition.Y - floor) / -look.Y, 250f );
			if ( _fall != null )
				_fall.GlobalPosition = ahead with { Y = floor + (rain ? 45f : 28f) };
		}
		else if ( _fall != null )
			_fall.GlobalPosition = ahead + Vector3.Up * (rain ? 18f : 6f);
		if ( _splashes != null )
		{
			_splashes.Visible = SplashHeight != null;
			_splashes.GlobalPosition = ahead with { Y = SplashHeight ?? 0f };
		}
	}

	private GpuParticles3D Emitter( int amount, double lifetime, Vector3 extents, Mesh mesh )
	{
		var emitter = new GpuParticles3D
		{
			Amount = amount,
			Lifetime = lifetime,
			Preprocess = lifetime,
			LocalCoords = false,
			DrawPass1 = mesh,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			VisibilityAabb = new Aabb( new Vector3( -100, -100, -100 ), new Vector3( 200, 200, 200 ) ),
			ProcessMaterial = new ParticleProcessMaterial
			{
				EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
				EmissionBoxExtents = extents,
			},
		};
		AddChild( emitter );
		return emitter;
	}

	private GpuParticles3D Splashes()
	{
		var mesh = new PlaneMesh { Size = new Vector2( 1.3f, 1.3f ), Material = new ShaderMaterial { Shader = new Shader { Code = SplashShader } } };
		var splashes = Emitter( OverGround ? 2600 : 1400, 0.45, OverGround ? new Vector3( 110, 0.05f, 90 ) : new Vector3( 50, 0.05f, 50 ), mesh );
		var material = (ParticleProcessMaterial)splashes.ProcessMaterial;
		material.Gravity = Vector3.Zero;
		material.InitialVelocityMin = material.InitialVelocityMax = 0f;
		var grow = new Curve();
		grow.AddPoint( new Vector2( 0, 0.15f ) );
		grow.AddPoint( new Vector2( 1, 1f ) );
		material.ScaleCurve = new CurveTexture { Curve = grow };
		var fade = new Gradient();
		fade.SetColor( 0, new Color( 1, 1, 1, 0.7f ) );
		fade.SetColor( 1, new Color( 1, 1, 1, 0f ) );
		material.ColorRamp = new GradientTexture1D { Gradient = fade };
		return splashes;
	}

	private static QuadMesh Quad( Vector2 size, string shader )
		=> new() { Size = size, Material = new ShaderMaterial { Shader = new Shader { Code = shader } } };
}
