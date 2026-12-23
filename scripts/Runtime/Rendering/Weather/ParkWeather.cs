using Godot;

/// <summary>
/// The weather over a park: rain or snow, storms with lightning and thunder, and the light
/// that goes with them. The debug menu sets it today; game events are to use the same call.
/// The look is OpenTPI's; thunder and rain are the park's cat_ambient events 32 and 33.
/// </summary>
public sealed partial class ParkWeather : Node3D
{
	public enum Kind
	{
		Clear,
		Rain,
		Storm,
		Snow,
	}

	private const int GlobalAmbient = 8, ThunderEvent = 32, RainEvent = 33;
	private const float ChangeSeconds = 3f;

	private readonly LevelLoader _loader;
	private readonly PrecipitationEffect _fall = new() { OverGround = true };
	private readonly LightningEffect _lightning = new();
	private readonly AudioStreamPlayer _rain = new(), _thunder = new();
	private ParkSoundBank? _bank;
	private System.Threading.Tasks.Task<byte[]?>? _rainSound, _thunderSound;
	private ParkSoundBank.Sample? _rainSample, _thunderSample;
	private Godot.Environment? _environment;
	private Camera3D? _camera;
	private bool _adjusted, _fogged, _adjustmentWas, _fogWas;
	private float _brightnessWas, _saturationWas, _fogBeginWas, _fogEndWas, _fogCurveWas;
	private Color _fogColourWas;
	private float _gloom, _nextStrike, _thunderIn = -1f;

	public Kind Current { get; private set; }
	public int Strikes { get; private set; }

	public ParkWeather( LevelLoader loader )
	{
		_loader = loader;
		Name = "ParkWeather";
	}

	public override void _Ready()
	{
		AddChild( _fall );
		AddChild( _lightning );
		AddChild( _rain );
		AddChild( _thunder );
		_environment = _loader.GetParent()?.GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" )?.Environment;
		if ( _environment == null )
			return;
		_adjustmentWas = _environment.AdjustmentEnabled;
		_brightnessWas = _environment.AdjustmentBrightness;
		_saturationWas = _environment.AdjustmentSaturation;
		_fogBeginWas = _environment.FogDepthBegin;
		_fogEndWas = _environment.FogDepthEnd;
		_fogCurveWas = _environment.FogDepthCurve;
		_fogColourWas = _environment.FogLightColor;
	}

	public void Set( Kind kind, Camera3D camera )
	{
		_camera = camera;
		if ( kind == Current )
			return;
		Current = kind;
		_fall.SetMode( kind switch
		{
			Kind.Rain or Kind.Storm => PrecipitationEffect.Mode.Rain,
			Kind.Snow => PrecipitationEffect.Mode.Snow,
			_ => PrecipitationEffect.Mode.None,
		}, camera );
		_fall.SetDensity( kind == Kind.Rain ? 0.65f : 1f );
		_nextStrike = 1.5f;
		_thunderIn = -1f;
		if ( kind is not (Kind.Rain or Kind.Storm) )
			_rain.Stop();
	}

	/// <summary>One bolt ahead of the camera, whatever the weather.</summary>
	public void Strike( Camera3D camera )
	{
		_camera = camera;
		_lightning.TriggerNearCamera( camera );
		Strikes++;
		_thunderIn = 0.3f + GD.Randf() * 1.5f;
	}

	public override void _Process( double delta )
	{
		if ( _camera == null || !GodotObject.IsInstanceValid( _camera ) )
			return;
		float step = (float)delta;

		if ( Current == Kind.Storm && (_nextStrike -= step) <= 0f )
		{
			Strike( _camera );
			_nextStrike = 4f + GD.Randf() * 7f;
		}
		if ( _thunderIn >= 0f && (_thunderIn -= step) < 0f )
			(_thunderSample, _thunderSound) = Request( ThunderEvent );
		if ( Current is Kind.Rain or Kind.Storm && !_rain.Playing && _rainSound == null )
			(_rainSample, _rainSound) = Request( RainEvent );
		Play( ref _rainSound, _rainSample, _rain, RainEvent, loop: true, Current == Kind.Storm ? 1f : 0.7f );
		Play( ref _thunderSound, _thunderSample, _thunder, ThunderEvent, loop: false, 1f );

		// Drops and flakes hit the ground under the point being looked at.
		var look = -_camera.GlobalTransform.Basis.Z;
		if ( look.Y < -0.05f )
		{
			var at = _camera.GlobalPosition + look * (_camera.GlobalPosition.Y / -look.Y);
			if ( _loader.TryGetTerrainHeightAtWorldXZ( at.X, at.Z, out float ground ) )
				_fall.SplashHeight = ground + 0.3f;
		}

		float wanted = Current switch { Kind.Storm => 1f, Kind.Rain => 0.55f, Kind.Snow => 0.25f, _ => 0f };
		_gloom = Mathf.MoveToward( _gloom, wanted, step / ChangeSeconds );
		Light();
	}

	private (ParkSoundBank.Sample?, System.Threading.Tasks.Task<byte[]?>?) Request( int id )
	{
		_bank ??= new ParkSoundBank( (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem, _loader.CurrentLevel );
		return _bank.Select( GlobalAmbient, id ) is { } sample ? (sample, _bank.Decode( sample )) : (null, null);
	}

	private void Play( ref System.Threading.Tasks.Task<byte[]?>? pending, ParkSoundBank.Sample? sample,
		AudioStreamPlayer player, int id, bool loop, float volume )
	{
		if ( pending is not { IsCompleted: true } )
			return;
		if ( pending.IsCompletedSuccessfully && pending.Result is { } pcm )
		{
			player.Stream = _bank!.Stream( GlobalAmbient, id, pcm, loop );
			// The rain event's own gain is the wind system's 1%; its volume follows the weather.
			player.VolumeDb = Mathf.LinearToDb( Mathf.Max( 0.0001f,
				(loop ? 0.6f : sample!.Gain) * volume * GameOptions.EffectsVolumePercent / 100f ) );
			player.Play();
		}
		pending = null;
	}

	// Darker, greyer and hazier as the weather closes in; a bolt lights it all up.
	private void Light()
	{
		if ( _environment == null )
			return;
		// The clouds close in with the weather.
		(_environment.Sky?.SkyMaterial as ShaderMaterial)?.SetShaderParameter( "storm", _gloom );
		bool active = _gloom > 0.001f || _lightning.Flash > 0f;
		if ( active )
		{
			_adjusted = true;
			_environment.AdjustmentEnabled = true;
			_environment.AdjustmentBrightness = _brightnessWas * (1f - _gloom * (Current == Kind.Snow ? 0f : 0.34f) + _lightning.Flash * 0.7f);
			_environment.AdjustmentSaturation = _saturationWas * (1f - _gloom * 0.4f);
		}
		else if ( _adjusted )
		{
			_adjusted = false;
			_environment.AdjustmentEnabled = _adjustmentWas;
			_environment.AdjustmentBrightness = _brightnessWas;
			_environment.AdjustmentSaturation = _saturationWas;
		}

		if ( _gloom > 0.001f )
		{
			if ( !_fogged )
			{
				_fogged = true;
				_fogWas = _environment.FogEnabled;
			}
			_environment.FogEnabled = true;
			_environment.FogDepthBegin = 90f;
			_environment.FogDepthEnd = Mathf.Lerp( 1400f, 520f, _gloom );
			_environment.FogDepthCurve = 1f;
			_environment.FogLightColor = Current == Kind.Snow ? new Color( 0.82f, 0.86f, 0.92f ) : new Color( 0.36f, 0.42f, 0.5f );
		}
		else if ( _fogged )
			RestoreFog();
	}

	private void RestoreFog()
	{
		_fogged = false;
		_environment!.FogEnabled = _fogWas;
		_environment.FogDepthBegin = _fogBeginWas;
		_environment.FogDepthEnd = _fogEndWas;
		_environment.FogDepthCurve = _fogCurveWas;
		_environment.FogLightColor = _fogColourWas;
	}

	public override void _ExitTree()
	{
		if ( _environment == null )
			return;
		(_environment.Sky?.SkyMaterial as ShaderMaterial)?.SetShaderParameter( "storm", 0f );
		if ( _adjusted )
		{
			_environment.AdjustmentEnabled = _adjustmentWas;
			_environment.AdjustmentBrightness = _brightnessWas;
			_environment.AdjustmentSaturation = _saturationWas;
		}
		if ( _fogged )
			RestoreFog();
	}
}
