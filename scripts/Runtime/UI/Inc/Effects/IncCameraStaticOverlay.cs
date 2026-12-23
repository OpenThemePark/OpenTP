using Godot;

public sealed partial class IncCameraStaticOverlay : Control
{
	private const float AttackSeconds = 0.04f;
	private const float HoldSeconds = 0.08f;
	private const float ReleaseSeconds = 0.28f;

	private ShaderMaterial _material = null!;
	private float _elapsed;
	private bool _playing;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		ProcessMode = ProcessModeEnum.Always;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Visible = false;
		ZIndex = 200;

		_material = new ShaderMaterial
		{
			Shader = GD.Load<Shader>( "res://shaders/camera_static_noise.gdshader" ),
		};
		_material.SetShaderParameter( "Strength", 0.0f );

		var rect = new ColorRect
		{
			MouseFilter = MouseFilterEnum.Ignore,
			Material = _material,
		};
		rect.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		AddChild( rect );
	}

	public void Play()
	{
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.CameraStatic );
		_elapsed = 0f;
		_playing = true;
		Visible = true;
		SetStrength( 1f );
	}

	public override void _Process( double delta )
	{
		if ( !_playing )
			return;

		_elapsed += (float)delta;
		float total = AttackSeconds + HoldSeconds + ReleaseSeconds;
		if ( _elapsed >= total )
		{
			_playing = false;
			Visible = false;
			SetStrength( 0f );
			return;
		}

		if ( _elapsed < AttackSeconds )
		{
			SetStrength( Mathf.Clamp( _elapsed / AttackSeconds, 0f, 1f ) );
			return;
		}

		if ( _elapsed < AttackSeconds + HoldSeconds )
		{
			SetStrength( 1f );
			return;
		}

		float releaseElapsed = _elapsed - AttackSeconds - HoldSeconds;
		SetStrength( 1f - Mathf.Clamp( releaseElapsed / ReleaseSeconds, 0f, 1f ) );
	}

	private void SetStrength( float strength )
		=> _material.SetShaderParameter( "Strength", strength );
}
