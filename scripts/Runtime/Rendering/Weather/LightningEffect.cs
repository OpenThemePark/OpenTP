using Godot;
using System.Collections.Generic;

/// <summary>
/// A forked bolt of OpenTPI's own design: a jagged channel with side branches, a bright
/// core in a soft halo, a few flickering return strokes and a light where it lands.
/// </summary>
public sealed partial class LightningEffect : Node3D
{
	private const string BoltShader = """
		shader_type spatial;
		render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;
		uniform vec3 tint : source_color;
		uniform float sharpness = 1.0;
		uniform float strength = 1.0;
		uniform float intensity = 1.0;
		void fragment() {
			float across = 1.0 - abs(UV.x * 2.0 - 1.0);
			ALBEDO = tint;
			ALPHA = pow(across, sharpness) * strength * intensity * COLOR.a;
		}
		""";

	// Return strokes: seconds, brightness.
	private static readonly (float At, float Value)[] Flicker =
		{ (0f, 1f), (0.05f, 0.2f), (0.09f, 0.95f), (0.16f, 0.1f), (0.22f, 0.8f), (0.55f, 0f) };

	private readonly MeshInstance3D _mesh = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
	private readonly OmniLight3D _light = new() { LightColor = new Color( 0.7f, 0.78f, 1f ), OmniRange = 120f, LightEnergy = 0f };
	private ShaderMaterial _core = null!, _halo = null!;
	private float _age = 10f;

	/// <summary>Brightness of the current bolt, 0 to 1, for skies and screen flashes.</summary>
	public float Flash { get; private set; }

	public LightningEffect() => Name = "Lightning";

	public override void _Ready()
	{
		var shader = new Shader { Code = BoltShader };
		ShaderMaterial Material( Color tint, float sharpness, float strength )
		{
			var material = new ShaderMaterial { Shader = shader };
			material.SetShaderParameter( "tint", tint );
			material.SetShaderParameter( "sharpness", sharpness );
			material.SetShaderParameter( "strength", strength );
			return material;
		}
		_halo = Material( new Color( 0.45f, 0.5f, 1f ), 2.6f, 0.55f );
		_core = Material( new Color( 0.96f, 0.97f, 1f ), 0.6f, 1f );
		AddChild( _mesh );
		AddChild( _light );
		_mesh.Visible = false;
	}

	public void TriggerNearCamera( Camera3D camera )
	{
		var ahead = camera.GlobalPosition - camera.GlobalTransform.Basis.Z * 60f;
		var ground = new Vector3( ahead.X + (GD.Randf() - 0.5f) * 30f, 0, ahead.Z + (GD.Randf() - 0.5f) * 30f );
		Strike( ground, ground + new Vector3( (GD.Randf() - 0.5f) * 30f, 120f, (GD.Randf() - 0.5f) * 30f ), camera );
	}

	public void Strike( Vector3 ground, Vector3 top, Camera3D camera )
	{
		var channel = Jagged( top, ground, 7, 0.2f );
		var paths = new List<(List<Vector3> Points, float Width)> { (channel, 1f) };
		int forks = 4 + (int)(GD.Randi() % 4);
		for ( int i = 0; i < forks; i++ )
		{
			int from = (int)(GD.Randi() % (channel.Count * 3 / 4));
			var start = channel[from];
			float length = (start.Y - ground.Y) * (0.2f + GD.Randf() * 0.35f);
			var end = start + new Vector3( (GD.Randf() - 0.5f) * 1.6f, -0.5f - GD.Randf() * 0.5f, (GD.Randf() - 0.5f) * 1.6f ) * length;
			paths.Add( (Jagged( start, end, 5, 0.25f ), 0.45f) );
		}

		var eye = camera.GlobalPosition;
		float scale = Mathf.Clamp( eye.DistanceTo( ground with { Y = eye.Y } ) / 120f, 0.5f, 3f );
		var mesh = new ArrayMesh();
		AddRibbons( mesh, paths, 6f * scale, eye, _halo );
		AddRibbons( mesh, paths, 0.7f * scale, eye, _core );
		_mesh.Mesh = mesh;
		_mesh.Visible = true;
		_light.Position = ground + Vector3.Up * 14f;
		_age = 0f;
		Glow( 1f );
	}

	public override void _Process( double delta )
	{
		if ( !_mesh.Visible )
			return;
		_age += (float)delta;
		if ( _age >= Flicker[^1].At )
		{
			Glow( 0f );
			_mesh.Visible = false;
			return;
		}
		int i = 1;
		while ( Flicker[i].At < _age ) i++;
		var (a, b) = (Flicker[i - 1], Flicker[i]);
		Glow( Mathf.Lerp( a.Value, b.Value, (_age - a.At) / (b.At - a.At) ) );
	}

	private void Glow( float value )
	{
		Flash = value;
		_core.SetShaderParameter( "intensity", value );
		_halo.SetShaderParameter( "intensity", value );
		_light.LightEnergy = value * 6f;
	}

	// Midpoint displacement: each pass halves the segments and the sideways jitter.
	private static List<Vector3> Jagged( Vector3 from, Vector3 to, int passes, float roughness )
	{
		var points = new List<Vector3> { from, to };
		float jitter = from.DistanceTo( to ) * roughness;
		for ( int pass = 0; pass < passes; pass++, jitter *= 0.52f )
			for ( int i = points.Count - 1; i > 0; i-- )
				points.Insert( i, (points[i - 1] + points[i]) * 0.5f
					+ new Vector3( GD.Randf() - 0.5f, (GD.Randf() - 0.5f) * 0.4f, GD.Randf() - 0.5f ) * jitter );
		return points;
	}

	private static void AddRibbons( ArrayMesh mesh, List<(List<Vector3> Points, float Width)> paths, float width,
		Vector3 eye, Material material )
	{
		var tool = new SurfaceTool();
		tool.Begin( Mesh.PrimitiveType.Triangles );
		foreach ( var (points, share) in paths )
		{
			var sides = new Vector3[points.Count];
			for ( int i = 0; i < points.Count; i++ )
			{
				var along = points[Mathf.Min( i + 1, points.Count - 1 )] - points[Mathf.Max( i - 1, 0 )];
				// Branches thin out and fade towards their tip.
				float taper = share < 1f ? 1f - (float)i / (points.Count - 1) : 1f;
				sides[i] = along.Cross( eye - points[i] ).Normalized() * (width * share * (0.3f + 0.7f * taper) * 0.5f);
			}
			for ( int i = 0; i + 1 < points.Count; i++ )
			{
				void Vertex( int at, float u )
				{
					float fade = share < 1f ? 1f - (float)at / points.Count : 1f;
					tool.SetColor( new Color( 1, 1, 1, fade ) );
					tool.SetUV( new Vector2( u, 0 ) );
					tool.AddVertex( points[at] + sides[at] * (u * 2f - 1f) );
				}
				Vertex( i, 0 ); Vertex( i, 1 ); Vertex( i + 1, 1 );
				Vertex( i, 0 ); Vertex( i + 1, 1 ); Vertex( i + 1, 0 );
			}
		}
		tool.Commit( mesh );
		mesh.SurfaceSetMaterial( mesh.GetSurfaceCount() - 1, material );
	}
}
