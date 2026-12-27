using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class AdvisorDialogue : CanvasLayer
{
	// Over the park and its bar, behind every window: the close button is bottom right.
	internal const int UnderWindows = 22;

	// Global advisor.MD2 marker keys (mask 0x400). Eyes and lids follow
	// the MD2 visibility tracks independently of costume selection.
	internal static int PartId( string name ) => name switch
	{
		"Left Antennae" => 19, "Right Antennae" => 20, "Right hand" => 21,
		"Spatula" => 14, "Fast Food Hat" => 13, "Wooly Hat" => 3,
		"Ticket Hat" => 9, "Kiosk Hat" => 8, "Bowler Hat" => 11, "Bowler_BTie" => 12,
		"Security Hat" => 6, "Handyman Hat" => 7, "Hardhat" => 5, "Garden hat" => 24,
		"Research Hat" => 10,
		_ => 0
	};

	// Pieces a cue puts on: the switchable parts above and each park presenter's own headgear.
	// Every clip lists them as hidden; the cue shows them again.
	internal static bool Worn( string name )
		=> PartId( name ) != 0 || name is "Pith Helmet" or "Axe" or "Axe R Antennae" or "Axe L Antennae"
			or "Space Helmet" or "Fantasy Helm";

	// Global model branch of Advisor_InitSpeechCueTable (00708bf0),
	// grouped by SP sound ID for manual calls. Theme slots are separate.
	private static int Costume( int speech ) => GameData.Active == OpenTP.GameTitle.World ? 0 : speech switch
	{
		>= 13 and <= 18 or >= 20 and <= 22 or >= 52 and <= 57 or >= 95 and <= 97 or >= 110 and <= 112 or >= 125
			and <= 127 or >= 140 and <= 142 or >= 155 and <= 157 or >= 179 and <= 181 or >= 188 and <= 193 or >=
			196 and <= 204 or >= 209 and <= 212 or >= 217 and <= 220 or 329 or >= 426 and <= 431 or >= 481 and <=
			483 or 526 or 623 or >= 635 and <= 636 or >= 824 and <= 825 or 827 or 847 or 911 or 917 or 923 or 929
			or >= 951 and <= 952 or 967 => 5,
		>= 32 and <= 40 or >= 64 and <= 72 or >= 101 and <= 103 or >= 116 and <= 118 or >= 131 and <= 133 or >=
			146 and <= 148 or >= 161 and <= 163 or >= 291 and <= 292 or 331 or >= 340 and <= 341 or >= 688 and <=
			689 or 829 or 844 or 913 or 919 or 925 or 931 or 969 => 6,
		>= 23 and <= 31 or >= 58 and <= 63 or >= 98 and <= 100 or >= 113 and <= 115 or >= 128 and <= 130 or >=
			143 and <= 145 or >= 158 and <= 160 or >= 233 and <= 239 or 325 or >= 336 and <= 339 or >= 676 and <=
			679 or 840 or 875 or 912 or 918 or 924 or 930 or 968 or 982 => 7,
		507 or 510 or 512 or 515 or 517 or 520 or 522 or 525 => 8,
		>= 1 and <= 6 or >= 342 and <= 345 or >= 399 and <= 410 or >= 484 and <= 495 => 9,
		>= 44 and <= 51 or >= 107 and <= 109 or >= 122 and <= 124 or >= 137 and <= 139 or >= 167 and <= 169 or
			>= 176 and <= 178 or >= 182 and <= 187 or >= 207 and <= 208 or >= 215 and <= 216 or 223 or >= 282 and
			<= 290 or 333 or >= 432 and <= 439 or >= 670 and <= 671 or >= 749 and <= 752 or >= 756 and <= 758 or
			830 or 857 or 915 or 921 or 927 or 933 or 942 or >= 983 and <= 986 or 988 => 10,
		>= 242 and <= 245 or >= 296 and <= 299 or >= 302 and <= 311 or >= 414 and <= 425 or >= 633 and <= 634
			or >= 774 and <= 813 => 11,
		>= 7 and <= 12 or 506 or >= 508 and <= 509 or 511 or >= 513 and <= 514 or 516 or >= 518 and <= 519 or
			521 or >= 523 and <= 524 => 13,
		>= 637 and <= 669 or >= 672 and <= 673 or 759 or >= 854 and <= 855 or 916 or 922 or 928 or 934 or >=
			978 and <= 979 or >= 991 and <= 992 => 24,
		_ => 0
	};

	private readonly List<(int Surface, int Part, Material? Original)> _parts = new();
	private int _costume;
	private readonly AudioStreamPlayer _voice = new() { Name = "Voice" };
	private readonly Dictionary<int, (Node Node, double Seconds)> _motions = new();
	private readonly List<int> _sequence = new();
	private readonly Random _random = new();
	private readonly int[] _mouths = new int[5];
	private readonly Material?[] _materials = new Material?[5];
	private readonly ShaderMaterial _hidden = new()
	{
		Shader = new Shader { Code = "shader_type spatial; void fragment() { discard; }" }
	};
	private MeshInstance3D _mesh = null!;
	private LevelLoader _loader = null!;
	private int[] _limits = Array.Empty<int>();
	private int _boundary, _mouth = -1, _motion;
	// 00716230 sets the epoch to now - 200 ms, then defers both the voice
	// and LIP boundaries by 1000 ms for sequences starting with M14.
	private const double VoiceDelay = 0.8;
	private bool _pendingVoice;
	private double _elapsed, _nextMouth, _start;

	internal static int[] ReadLips( byte[] bytes )
	{
		using var reader = new BinaryReader( new MemoryStream( bytes ) );
		var limits = new List<int>();
		while ( reader.BaseStream.Position + 4 <= bytes.Length )
		{
			int us = reader.ReadInt32();
			if ( us == -1 ) return limits.ToArray();
			if ( us < 0 || (limits.Count > 0 && us / 1000 < limits[^1]) ) break;
			limits.Add( us / 1000 );
		}
		throw new InvalidDataException( "Invalid LIP timeline" );
	}

	internal void Setup( LevelLoader loader, Node3D model )
	{
		_loader = loader;
		AddChild( _voice );
		var size = new Vector2I( 480, 480 );
		var container = new SubViewportContainer { Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
		AddChild( container );
		container.SetAnchorsAndOffsetsPreset( Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.KeepSize, 0 );
		// Clear of the park's bottom bar.
		container.Position += Vector2.Up * new GameUiScale( 2f ).F( IncHudOverlay.BarHeight );
		container.TextureFilter = Control.TextureFilterEnum.Linear;
		var view = new SubViewport { Size = size, TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X };
		container.AddChild( view );
		view.AddChild( model );
		var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 58, Position = new Vector3( 0, 3, 120 ) };
		view.AddChild( camera );
		// Presentation lighting for the unpainted glove geometry. Other
		// surfaces use their original baked texture shading.
		camera.Environment = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.ClearColor,
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = Colors.White, AmbientLightEnergy = 0.38f
		};
		view.AddChild( new DirectionalLight3D { RotationDegrees = new Vector3( -20, -25, 0 ), LightEnergy = 0.65f } );
		loader.SetAnimationsPlayingUnder( model, false );
		foreach ( var node in model.FindChildren( "*", "", true, false ) )
		{
			if ( node is MeshInstance3D mesh && node.HasMeta( "SurfaceNames" ) ) _mesh = mesh;
			if ( !node.HasMeta( "dbg_anim_file" ) ) continue;
			string stem = Path.GetFileNameWithoutExtension( node.GetMeta( "dbg_anim_file" ).AsString() );
			// "advisorM3" (global) or "Advisor_JUNm3" (a World park's own presenter).
			var motion = System.Text.RegularExpressions.Regex.Match( stem, @"^advisor(_[a-z]+)?m(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase );
			if ( !motion.Success ) continue;
			int id = int.Parse( motion.Groups[2].Value );
			// Animation_GetMovementDurationMs (004e0b20) truncates to whole ms.
			int ticks = node.GetMeta( "dbg_anim_display_frames", 0 ).AsInt32();
			double duration = (ticks * 1000 / 30) / 1000.0;
			if ( duration > 0 ) _motions[id] = (node, duration);
		}
		foreach ( int id in Enumerable.Range( 1, 15 ) )
			if ( !_motions.ContainsKey( id ) ) throw new InvalidDataException( $"Missing advisor M{id}" );
		var names = _mesh.GetMeta( "SurfaceNames" ).AsString().Split( '|' );
		string[] shapes = { "Mouth1a", "Mouth1d", "Mouth1c", "Mouth1e", "Mouth1b" };
		for ( int i = 0; i < shapes.Length; i++ )
		{
			int surface = Array.FindIndex( names, n => n.Equals( shapes[i], StringComparison.OrdinalIgnoreCase ) );
			if ( surface < 0 ) throw new InvalidDataException( shapes[i] );
			_mouths[i] = surface;
			_materials[i] = _mesh.GetSurfaceOverrideMaterial( surface );
		}
		for ( int i = 0; i < names.Length; i++ )
		{
			int split = names[i].LastIndexOf( '#' );
			if ( split >= 0 && int.TryParse( names[i][(split + 1)..], out int part ) )
				_parts.Add( (i, part, _mesh.GetSurfaceOverrideMaterial( i )) );
		}
	}

	/// <summary>
	/// A World park's introduction. M16 lasts exactly as long as the park's sp_001 in all four
	/// parks; the M14 entrance and M15 exit around it follow the global advisor's sequences.
	/// </summary>
	internal void Present( AudioStreamWav voice, int[] limits )
	{
		if ( !_motions.ContainsKey( 16 ) ) throw new InvalidDataException( "Missing advisor M16" );
		Play( voice, limits, 0, presentation: true );
	}

	/// <summary>True while the advisor is on screen.</summary>
	internal bool Speaking => Visible;
	internal bool Busy => Visible || _voice.Playing;

	// Generated sequences only. 00715985 zeros M14 for budgeting. 00715b44
	// includes M15, then 007167cf adds M15 again and one second.
	internal int GeneratedDurationMs => 1000 + (int)Math.Round( 1000 *
		(_sequence.Skip( 1 ).Sum( id => _motions[id].Seconds ) + _motions[15].Seconds) );

	internal void Play( AudioStreamWav voice, int[] limits, int speech, bool presentation = false )
	{
		Stop();
		// A park presenter wears its own model: every part of it stays.
		_costume = presentation ? 0 : Costume( speech );
		_limits = limits;
		_boundary = _motion = 0;
		_elapsed = _start = _nextMouth = 0;
		_sequence.Clear();
		_sequence.Add( 14 );
		// Global presets from 00708bf0 and 009dd350 (stride 0x50).
		// The empty rows for SP_0095 and SP_0292 fall through to generation.
		if ( presentation ) _sequence.Add( 16 );
		else if ( speech == 127 ) _sequence.AddRange( new[] { 11, 1, 12, 1 } );
		else if ( speech == 204 ) _sequence.AddRange( new[] { 11, 9 } );
		else BuildGestures( voice.GetLength() );
		_sequence.Add( 15 );
		_loader.ResetAdvisorPose( _mesh );
		_loader.SeekAnimation( _motions[14].Node, 0 );
		ApplyCostume();
		_voice.Stream = voice;
		_voice.SetMeta( "speech", speech );
		_pendingVoice = true;
		Show();
		SetProcess( true );
	}

	private void BuildGestures( double seconds )
	{
		// 00715850 zeroes the entrance duration for gesture budgeting only.
		double left = seconds + 0.5;
		while ( left > 0 && _sequence.Count < 19 )
		{
			int id = _random.Next( 1, 11 );
			if ( _motions[id].Seconds > left )
			{
				id = 1;
				while ( id < 10 && _motions[id].Seconds < left ) id++;
			}
			_sequence.Add( id );
			left -= _motions[id].Seconds;
		}
	}

	internal void Stop()
	{
		_pendingVoice = false;
		_voice.Stop();
		SetProcess( false );
		Hide();
		_mouth = 0;
	}

	// Compact animation rebuilds the surface overrides on every seek.
	private void ApplyCostume()
	{
		foreach ( var (surface, part, original) in _parts )
		{
			bool enabled = part switch
			{
				19 or 20 => _costume is 0 or 8,
				21 => _costume != 13,
				14 => _costume == 13,
				12 => _costume == 11,
				_ => part == _costume
			};
			_mesh.SetSurfaceOverrideMaterial( surface, enabled ? original : _hidden );
		}
		foreach ( int surface in _mouths )
			_mesh.SetSurfaceOverrideMaterial( surface, surface == _mouths[_mouth] ? _materials[_mouth] : _hidden );
	}

	public override void _Process( double delta )
	{
		if ( _sequence.Count == 0 ) return;
		_elapsed += delta;
		if ( _pendingVoice && _elapsed >= VoiceDelay )
		{
			_pendingVoice = false;
			_voice.Play();
		}

		// Movement runs on the animation clock, lips on audible playback.
		if ( _voice.Playing )
		{
			double spoken = _voice.GetPlaybackPosition() + AudioServer.GetTimeSinceLastMix() - AudioServer.GetOutputLatency();
			while ( _boundary < _limits.Length && spoken * 1000 > _limits[_boundary] ) _boundary++;
		}
		if ( !_voice.Playing || _boundary >= _limits.Length || _boundary % 2 != 0 ) _mouth = 0;
		else if ( _elapsed >= _nextMouth )
		{
			_mouth = _random.Next( 5 );
			_nextMouth = _elapsed + 0.1;
		}
		while ( _elapsed - _start >= _motions[_sequence[_motion]].Seconds )
		{
			var finished = _motions[_sequence[_motion]];
			_loader.SeekAnimation( finished.Node, 1 );
			_start += finished.Seconds;
			if ( ++_motion == _sequence.Count )
			{
				ApplyCostume();
				// A localized recording may outlast its preset. Let the sound
				// finish after the model leaves the screen (00716ed0).
				Hide();
				SetProcess( false );
				return;
			}
		}
		var current = _motions[_sequence[_motion]];
		_loader.SeekAnimation( current.Node, (float)((_elapsed - _start) / current.Seconds) );
		ApplyCostume();
	}
}
