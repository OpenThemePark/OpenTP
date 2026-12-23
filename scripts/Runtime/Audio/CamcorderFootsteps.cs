using Godot;
using System.Collections.Generic;

// Presentation only. Never consume the simulation's random stream.
internal sealed class CamcorderFootsteps
{
	private readonly Dictionary<string, AudioStream> _clips = new();
	private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[3];
	private int _next;
	private int _take;
	private readonly Dictionary<string, int> _localCounts = new();

	// User recordings are optional. A checkout without them uses the CC0 bank.
	private string ClipKey( string surface )
	{
		if ( !_localCounts.TryGetValue( surface, out int count ) )
		{
			while ( Godot.FileAccess.FileExists( $"res://content/footsteps/local/{surface}{count + 1}.ogg" ) )
				count++;
			_localCounts[surface] = count;
		}
		if ( count > 0 )
			return $"local/{surface}{_take % count + 1}";
		int take = surface is "mud" or "gravel" ? 1 : _take % 4 + 1;
		return $"{surface}{take}";
	}

	private float _phase;

	internal static string Surface( string park, bool queue, bool path )
	{
		var (ground, walkway, line) = park.ToLowerInvariant() switch
		{
			"jungle" => ("grass", "mud", "plank"),
			"hallow" => ("gravel", "concrete", "concrete"),
			"fantasy" or "science" => ("grass", "mud", "mud"),
			"space" => ("gravel", "metal", "metal"),
			"water" => ("snow", "wood", "snow"),
			"arabian" => ("sand", "concrete", "carpet"),
			_ => ("", "", "")
		};
		return queue ? line : path ? walkway : ground;
	}

	internal void Reset()
	{
		_phase = 0;
		foreach ( var voice in _voices )
			voice?.Stop();
	}

	internal void Advance( CamcorderCamera camera, LevelLoader level, float distance, bool running )
	{
		if ( distance <= 0.0001f || GameOptions.EffectsVolumePercent <= 0 )
			return;

		// At 18 units/s, walk at 2 steps/s. Running also lengthens the stride.
		_phase += distance / ( running ? 12f : 9f );
		if ( _phase < 1f )
			return;
		_phase %= 1f; // Don't burst several sounds after a long frame.

		string surface = level.FootstepAt( camera.GroundPosition );
		if ( surface.Length == 0 )
			return;
		string key = ClipKey( surface );
		if ( !_clips.TryGetValue( key, out var clip ) )
		{
			string path = $"res://content/footsteps/{key}.ogg";
			clip = Godot.FileAccess.FileExists( path + ".import" ) || !Godot.FileAccess.FileExists( path )
				? GD.Load<AudioStream>( path )
				: AudioStreamOggVorbis.LoadFromFile( path );
			if ( clip == null )
				return;
			_clips[key] = clip;
		}

		// Let the previous foot's tail decay while the next foot lands.
		var voice = _voices[_next];
		if ( voice == null )
		{
			voice = new AudioStreamPlayer { Name = $"Footstep{_next}" };
			camera.AddChild( voice );
			_voices[_next] = voice;
		}
		_next = ( _next + 1 ) % _voices.Length;
		voice.Stream = clip;
		voice.PitchScale = ( _take++ % 2 == 0 ? 0.97f : 1.03f ) * ( running ? 1.06f : 1f );
		voice.VolumeDb = ( running ? -9f : -12f ) + Mathf.LinearToDb( GameOptions.EffectsVolumePercent / 100f );
		voice.Play();
	}
}
