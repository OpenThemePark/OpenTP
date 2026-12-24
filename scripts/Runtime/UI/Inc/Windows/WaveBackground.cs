using Godot;

/// <summary>
/// The wavy two-tone backdrop of the original windows: blue in Theme Park Inc's parks,
/// green in Theme Park World's. It fills its parent and takes the clicks meant for what it covers.
/// </summary>
public sealed partial class WaveBackground : ColorRect
{
	private const string Code = @"
shader_type canvas_item;
uniform vec4 light : source_color;
uniform vec4 dark : source_color;
uniform vec4 edge : source_color;
uniform vec2 size;
uniform float radius = 32.0;

void fragment() {
	vec2 p = UV * size;
	float along = p.x * 0.8 + p.y * 0.6;
	float across = p.y * 0.8 - p.x * 0.6;
	float wave = sin((along + sin(across / 26.0) * 18.0) * 6.28318 / 84.0);
	vec3 colour = mix(dark.rgb, light.rgb, smoothstep(-0.08, 0.08, wave));
	vec2 q = abs(p - size * 0.5) - size * 0.5 + radius;
	float d = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - radius;
	colour = mix(colour, edge.rgb, smoothstep(-11.0, -9.0, d));
	COLOR = vec4(colour, 1.0 - smoothstep(-1.0, 0.5, d));
}
";

	public override void _Ready()
	{
		bool world = GameData.Active == OpenTP.GameTitle.World;
		var material = new ShaderMaterial { Shader = new Shader { Code = Code } };
		material.SetShaderParameter( "light", new Color( world ? "5cbf4c" : "7ab8e6" ) );
		material.SetShaderParameter( "dark", new Color( world ? "4aad3f" : "66a6da" ) );
		material.SetShaderParameter( "edge", new Color( world ? "1f5a2c" : "1f4e80" ) );
		material.SetShaderParameter( "size", Size );
		Material = material;
		Resized += () => material.SetShaderParameter( "size", Size );
	}
}
