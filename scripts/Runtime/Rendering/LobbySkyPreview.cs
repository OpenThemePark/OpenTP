using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The lobby's sky: the game's cloud picture (Sky/skytop.tga) scrolling over a hazy
/// horizon, and the sea fading into it with the native fog range (007a5ea0). The nearest
/// island's SKYCOLOUR tints it; a storm darkens it and lightning lights it up.
/// </summary>
public partial class LobbySkyPreview : Node
{
	public readonly record struct Entry( int Id, Vector3 Focus, Color Color );

	// The native fog: 0xff44ddff from 50 to 250.
	private static readonly Color Haze = new( 0x44 / 255f, 0xdd / 255f, 1f );
	private static readonly Color Zenith = new( 0.14f, 0.52f, 0.85f );
	private const float FogBegin = 50f, FogEnd = 250f;

	private const string SkyShader = """
		shader_type sky;
		uniform vec3 horizon : source_color;
		uniform vec3 zenith : source_color;
		uniform sampler2D clouds : repeat_enable, filter_linear_mipmap;
		uniform float storm = 0.0;
		uniform float flash = 0.0;
		void sky() {
			float up = max(EYEDIR.y, 0.0);
			vec3 colour = mix(horizon, zenith, smoothstep(0.02, 0.5, up));
			vec2 plane = EYEDIR.xz / (up + 0.16);
			float far = texture(clouds, plane * 0.11 + TIME * vec2(0.0035, 0.0015)).r;
			float near = texture(clouds, plane * 0.27 - TIME * vec2(0.002, 0.006)).r;
			float body = smoothstep(0.02, 0.22, far * 0.65 + near * 0.35 + storm * 0.08);
			vec3 cloud = mix(vec3(0.27, 0.31, 0.36), vec3(0.85, 0.88, 0.9), smoothstep(0.03, 0.26, near));
			cloud *= mix(1.0, 0.12, storm);
			colour = mix(colour, cloud, body * smoothstep(0.03, 0.17, up));
			// Not at the horizon: the sea's fog has to keep meeting it.
			colour += flash * vec3(0.35, 0.4, 0.6) * (0.4 + body) * smoothstep(0.0, 0.3, up);
			COLOR = colour;
		}
		""";

	private readonly Camera3D _camera;
	private readonly Godot.Environment _environment;
	private readonly Node3D? _skyBox;
	private readonly Entry[] _entries;
	private readonly Godot.Environment.BGMode _previousMode;
	private readonly Sky? _previousSky;
	private readonly Color _previousFog;
	private readonly float _previousBegin, _previousEnd, _previousCurve;
	private readonly bool _previousSkyVisible, _previousFogEnabled;
	private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = SkyShader } };
	private Color _tint;
	private float _storm;

	/// <summary>Set by the lobby weather: darkness of the storm and brightness of a bolt.</summary>
	public float Storm { get; set; }
	public float Flash { get; set; }

	public LobbySkyPreview( Camera3D camera, Godot.Environment environment, Node3D? skyBox, IEnumerable<Entry> entries )
	{
		_camera = camera;
		_environment = environment;
		_skyBox = skyBox;
		_entries = entries.OrderBy( e => e.Id ).ToArray();
		_previousMode = environment.BackgroundMode;
		_previousSky = environment.Sky;
		_previousFog = environment.FogLightColor;
		_previousFogEnabled = environment.FogEnabled;
		_previousBegin = environment.FogDepthBegin;
		_previousEnd = environment.FogDepthEnd;
		_previousCurve = environment.FogDepthCurve;
		_previousSkyVisible = skyBox?.Visible ?? false;
	}

	public override void _Ready()
	{
		var fs = (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
		using var image = new Image();
		if ( fs.FileExists( "Sky/skytop.tga" ) && image.LoadTgaFromBuffer( fs.ReadAllBytes( "Sky/skytop.tga" ) ) == Error.Ok )
		{
			image.GenerateMipmaps();
			_material.SetShaderParameter( "clouds", ImageTexture.CreateFromImage( image ) );
		}
		_environment.Sky = new Sky { SkyMaterial = _material, RadianceSize = Sky.RadianceSizeEnum.Size32 };
		_environment.BackgroundMode = Godot.Environment.BGMode.Sky;
		// The park camera switches fog off, the lobby needs it to lose the sea in the distance.
		_environment.FogEnabled = true;
		_environment.FogDepthBegin = FogBegin;
		_environment.FogDepthEnd = FogEnd;
		_environment.FogDepthCurve = 1f;
		if ( _skyBox != null ) _skyBox.Visible = false;
		if ( _entries.Length > 0 ) _tint = Nearest().Color;
		_Process( 0 );
	}

	private Entry Nearest()
		=> _entries.MinBy( e => _camera.GlobalPosition.DistanceSquaredTo( e.Focus ) );

	public override void _Process( double delta )
	{
		if ( _entries.Length == 0 || !GodotObject.IsInstanceValid( _camera ) ) return;
		var nearest = Nearest();
		float step = Mathf.Min( 1f, (float)delta * 2f );
		_tint = _tint.Lerp( nearest.Color, step );
		_storm = Mathf.Lerp( _storm, Storm, step );

		// The haze is the sea's fog colour too: both ends of the horizon must match.
		var horizon = Haze.Lerp( _tint, 0.14f ).Darkened( _storm * 0.72f );
		var zenith = Zenith.Lerp( _tint, 0.3f ).Darkened( _storm * 0.8f );
		_material.SetShaderParameter( "horizon", horizon );
		_material.SetShaderParameter( "zenith", zenith );
		_material.SetShaderParameter( "storm", _storm );
		_material.SetShaderParameter( "flash", Flash );
		_environment.FogLightColor = horizon.Lerp( new Color( 0.7f, 0.75f, 1f ), Flash * 0.35f );
		SetMeta( "lobby_sky_island", nearest.Id );
	}

	public override void _ExitTree()
	{
		_environment.BackgroundMode = _previousMode;
		_environment.Sky = _previousSky;
		_environment.FogLightColor = _previousFog;
		_environment.FogEnabled = _previousFogEnabled;
		_environment.FogDepthBegin = _previousBegin;
		_environment.FogDepthEnd = _previousEnd;
		_environment.FogDepthCurve = _previousCurve;
		if ( GodotObject.IsInstanceValid( _skyBox ) ) _skyBox!.Visible = _previousSkyVisible;
	}
}
