using Godot;

/// <summary>
/// Prototype of a lighting pass over the parks (F6 panel): soft sun and ambient,
/// ambient occlusion, sun shadows and a rim light on the hovered object. On by default in the
/// parks using Forward+. Off uses the original unshaded look. Settings are not saved.
/// </summary>
public partial class ParkLighting : CanvasLayer
{
	private static ParkLighting? _current;

	private Godot.Environment? _environment;
	private DirectionalLight3D? _sun;
	private Color _themeAmbient, _themeSun;
	private float _themeSunEnergy;
	private bool _themeShadows;
	private bool _applied;
	private LevelLoader? _loader;
	private string _level = "";

	private PanelContainer _panel = null!;
	private CheckButton _enabled = null!, _occlusion = null!, _shadows = null!, _untile = null!;
	private HSlider _distance = null!;

	// One material for every blob, so the panel fades them all at once.
	private static readonly StandardMaterial3D BlobMaterial = new()
	{
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		AlbedoColor = new Color( 0f, 0f, 0f, 0f ),
		AlbedoTexture = new GradientTexture2D
		{
			Width = 64, Height = 64,
			Fill = GradientTexture2D.FillEnum.Radial,
			FillFrom = new Vector2( 0.5f, 0.5f ),
			FillTo = new Vector2( 0.5f, 0f ),
			Gradient = new Gradient { Offsets = [0.4f, 1f], Colors = [Colors.White, new Color( 1f, 1f, 1f, 0f )] },
		},
	};

	/// <summary>
	/// The soft spot under a sprite person, whose flat picture casts no sun shadow. Seen
	/// only with enhanced lighting and sun shadows on. Add it at the person's feet.
	/// </summary>
	public static MeshInstance3D CreateBlobShadow() => new()
	{
		Name = "blob_shadow",
		Mesh = new PlaneMesh { Size = new Vector2( 3f, 3f ), Material = BlobMaterial },
		Position = new Vector3( 0f, 0.15f, 0f ),
		CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
	};

	/// <summary>The level loader has just written the theme's own light colours.</summary>
	public static void ThemeApplied()
	{
		if ( _current == null )
			return;
		_current.Remember();
		_current.Apply();
	}

	public override void _Ready()
	{
		_current = this;
		Layer = 190;
		_environment = GetParent().GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" )?.Environment;
		_sun = GetParent().GetNodeOrNull<DirectionalLight3D>( "Sun" );
		_loader = GetParent().GetNodeOrNull<LevelLoader>( "LevelLoader" );
		Remember();
		BuildPanel();
		Apply();
	}

	public override void _ExitTree()
	{
		if ( _current != this )
			return;
		_current = null;
		SurfaceMaterials.SetLit( false );
	}

	public override void _UnhandledInput( InputEvent ev )
	{
		if ( ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F6 } )
		{
			_panel.Visible = !_panel.Visible;
			GetViewport().SetInputAsHandled();
		}
	}

	public override void _Process( double delta )
	{
		if ( _loader != null && _loader.CurrentLevel != _level )
			Apply();
	}

	private void Remember()
	{
		if ( _environment != null )
			_themeAmbient = _environment.AmbientLightColor;
		// The theme rewrites colours only: energy and shadows would be read back as ours.
		if ( _sun != null )
		{
			_themeSun = _sun.LightColor;
			if ( _applied )
				return;
			_themeSunEnergy = _sun.LightEnergy;
			_themeShadows = _sun.ShadowEnabled;
		}
	}

	private void Apply()
	{
		_level = _loader?.CurrentLevel ?? "";
		// The menu and the lobby set up their own light: leave them alone. The intro room
		// is lit softly, without cast shadows.
		bool intro = _level == "wIntro";
		bool park = _level is not ("menu" or "lobby" or "wIntro");
		bool on = park && _enabled.ButtonPressed;
		RenderingServer.GlobalShaderParameterSet( "park_untile", _untile.ButtonPressed ? 1f : 0f );
		SurfaceMaterials.SetLit( on || intro );

		BlobMaterial.AlbedoColor = new Color( 0f, 0f, 0f, on && _shadows.ButtonPressed ? 0.45f : 0f );

		if ( !on && !intro && !_applied )
			return;
		_applied = on || intro;
		if ( _environment != null )
		{
			// Screen space bounce light, and a tone curve that keeps bright ground from glaring.
			_environment.SsilEnabled = intro;
			_environment.SsilRadius = 6f;
			_environment.SsilIntensity = 1.2f;
			_environment.TonemapMode = intro ? Godot.Environment.ToneMapper.Filmic : Godot.Environment.ToneMapper.Linear;
		}

		if ( _environment != null )
		{
			// Flat open ground must come out as in the original, so only shadows darken it:
			// ambient 0.65 (0.827 in sRGB) + sun 0.44 x 0.795 (the wrap on a flat
			// surface under this sun) = 1.0 in linear light.
			_environment.AmbientLightColor = on ? new Color( 0.827f, 0.827f, 0.827f )
				: intro ? new Color( 0.76f, 0.74f, 0.72f ) : _themeAmbient;
			_environment.SsaoEnabled = intro || on && _occlusion.ButtonPressed;
			_environment.SsaoRadius = (float)_distance.Value;
			_environment.SsaoIntensity = 2f;
			_environment.SsaoLightAffect = 0.2f;
		}

		if ( _sun != null )
		{
			_sun.LightColor = on ? Colors.White : intro ? new Color( 1f, 0.95f, 0.86f ) : _themeSun;
			_sun.LightEnergy = on ? 0.44f : intro ? 0.4f : _themeSunEnergy;
			_sun.ShadowEnabled = on ? _shadows.ButtonPressed : !intro && _themeShadows;
			_sun.DirectionalShadowMaxDistance = 600f;
			_sun.ShadowBias = 0.15f;
			_sun.ShadowNormalBias = 2f;
		}
	}

	private void BuildPanel()
	{
		_panel = new PanelContainer { Visible = false, Position = new Vector2( 24, 120 ) };
		var rows = new VBoxContainer { CustomMinimumSize = new Vector2( 320, 0 ) };
		_panel.AddChild( rows );
		rows.AddChild( new Label { Text = "Lighting (F6)" } );
		// The enhanced pass assumes linear lighting and screen-space effects.
		// Compatibility renders in sRGB and clips the snow and its path edges.
		bool forward = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
		_enabled = Toggle( rows, "Enhanced lighting", forward );
		_occlusion = Toggle( rows, "Ambient occlusion", true );
		rows.AddChild( new Label { Text = "Occlusion distance" } );
		_distance = new HSlider { MinValue = 0.5, MaxValue = 8, Step = 0.1, Value = 3 };
		_distance.ValueChanged += _ => Apply();
		rows.AddChild( _distance );
		_shadows = Toggle( rows, "Sun shadows", true );
		_untile = Toggle( rows, "Varied ground", true );
		AddChild( _panel );
	}

	private CheckButton Toggle( Container rows, string text, bool on )
	{
		var button = new CheckButton { Name = text.Replace( " ", "" ), Text = text, ButtonPressed = on };
		button.Toggled += _ => Apply();
		rows.AddChild( button );
		return button;
	}
}
