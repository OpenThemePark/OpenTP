using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Weather and sounds of the chosen island, after the lobby update (007a4cd0): ambient
/// loop, random calls, lightning with thunder and rain that thickens near its island.
/// </summary>
public sealed partial class LobbyAtmosphere : Node3D
{
	// The native rolls its dice once per frame; taken as 30 frames a second.
	private const float FramesPerSecond = 30f;
	private const int ParkLobbySfx = 100, GlobalLobbySfx = 101;

	private readonly IReadOnlyList<LobbyController.Island> _islands;
	private readonly Dictionary<string, ParkSoundBank> _banks = new();
	private readonly List<(System.Threading.Tasks.Task<byte[]?> Pcm, ParkSoundBank Bank, int Kind, int Id, ParkSoundBank.Sample Sample, bool Loop, int Island)> _pending = new();
	private AudioStreamPlayer _loop = null!;
	private readonly AudioStreamPlayer[] _calls = new AudioStreamPlayer[6];
	private LightningEffect _lightning = null!;
	private PrecipitationEffect _rain = null!;
	private ColorRect _flash = null!;
	private Camera3D _camera = null!;
	private int _selected = -1, _next;
	private float _frames;

	public LobbyAtmosphere( IReadOnlyList<LobbyController.Island> islands )
	{
		_islands = islands;
		Name = "LobbyAtmosphere";
	}

	public int Strikes { get; private set; }
	public float RainAmount { get; private set; }
	public int Flyers { get; set; }
	/// <summary>Told about the storm, when the lobby has its sky.</summary>
	public LobbySkyPreview? Sky { get; set; }

	public void Init( Camera3D camera, ColorRect flash )
	{
		_camera = camera;
		_flash = flash;
		_loop = new AudioStreamPlayer();
		AddChild( _loop );
		for ( int i = 0; i < _calls.Length; i++ )
			AddChild( _calls[i] = new AudioStreamPlayer() );
		AddChild( _lightning = new LightningEffect() );
		AddChild( _rain = new PrecipitationEffect { SplashHeight = 0.4f } );
	}

	public void Select( int index )
	{
		if ( index == _selected )
			return;
		_selected = index;
		_loop.Stop();
		foreach ( var call in _calls )
			call.Stop();
	}

	public override void _Process( double delta )
	{
		if ( _selected < 0 )
			return;
		var island = _islands[_selected];

		// The island's own loop; a bank with several takes picks again each time.
		if ( !_loop.Playing && !_pending.Exists( p => p.Loop && p.Island == _selected ) )
			Request( island.Park, ParkLobbySfx, 2, loop: true );

		_frames += (float)delta * FramesPerSecond;
		for ( ; _frames >= 1f; _frames -= 1f )
		{
			if ( (GD.Randi() & 0xf) == 1 )
				Request( island.Park, ParkLobbySfx, 3 + (int)(GD.Randi() % 3), loop: false );
			if ( island.Lightning > 0 && (GD.Randi() & (uint)island.Lightning) == 1 )
				Strike( island );
		}

		for ( int i = _pending.Count - 1; i >= 0; i-- )
		{
			var sound = _pending[i];
			if ( !sound.Pcm.IsCompleted )
				continue;
			_pending.RemoveAt( i );
			if ( sound.Pcm.IsCompletedSuccessfully && sound.Pcm.Result is { } pcm && (!sound.Loop || sound.Island == _selected) )
			{
				var player = sound.Loop ? _loop : _calls[_next++ % _calls.Length];
				player.Stream = sound.Bank.Stream( sound.Kind, sound.Id, pcm, sound.Loop );
				player.VolumeDb = Mathf.LinearToDb( Mathf.Max( 0.0001f, sound.Sample.Gain * GameOptions.EffectsVolumePercent / 100f ) );
				player.Play();
			}
		}

		_flash.Color = new Color( 0.85f, 0.88f, 1f, _lightning.Flash * 0.14f );
		Rain();
		if ( Sky != null )
		{
			Sky.Storm = Mathf.Clamp( RainAmount / 150f, 0f, 1f );
			Sky.Flash = _lightning.Flash;
		}
	}

	// Density from the camera's mean horizontal distance to the rainy islands.
	private void Rain()
	{
		float sum = 0f;
		int rainy = 0;
		foreach ( var island in _islands )
		{
			if ( !island.Rainy )
				continue;
			var away = island.Focus - _camera.GlobalPosition;
			sum += away.X * away.X + away.Z * away.Z;
			rainy++;
		}
		double mean = rainy == 0 ? 0 : sum / rainy;
		double amount = rainy == 0 ? 0 : 1e17 / Math.Max( 1.0, mean * mean * mean * mean );
		RainAmount = amount < 20 ? 0f : (float)Math.Min( amount, 400 );
		var wanted = RainAmount > 0 ? PrecipitationEffect.Mode.Rain : PrecipitationEffect.Mode.None;
		if ( _rain.CurrentMode != wanted )
			_rain.SetMode( wanted, _camera );
		_rain.SetDensity( RainAmount / 220f );
	}

	private void Strike( LobbyController.Island island )
	{
		var top = new Vector3( island.Focus.X + GD.Randf() * 100f - 50f, 500f, island.Focus.Z + GD.Randf() * 100f - 50f );
		var ground = new Vector3( top.X + GD.Randf() * 20f - 10f, 0f, top.Z + GD.Randf() * 20f - 10f );
		_lightning.Strike( ground, top, _camera );
		Strikes++;
		Request( island.Park, GlobalLobbySfx, 1, loop: false );
	}

	private void Request( string park, int kind, int id, bool loop )
	{
		if ( !_banks.TryGetValue( park, out var bank ) )
			_banks[park] = bank = new ParkSoundBank( (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem, park );
		if ( bank.Select( kind, id ) is { } sample )
			_pending.Add( (bank.Decode( sample ), bank, kind, id, sample, loop, _selected) );
	}
}
