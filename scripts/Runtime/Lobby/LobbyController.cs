using Godot;
using System;
using System.Collections.Generic;

/// <summary>World ticket purchases and island access. See tp.exe 005af680 and 005e1dee.</summary>
public static partial class LobbyProgress
{
	public static int GoldenKeys { get => _debugKeys ?? _book.Keys(); set => _debugKeys = value; }

	public static int GoldenTickets => _book.Balance() + _debugTickets;
	private static readonly HashSet<string> DebugRevealed = new( StringComparer.OrdinalIgnoreCase );
	private static readonly HashSet<string> Revealed = new( StringComparer.OrdinalIgnoreCase );

	internal static void AddDebugTicket() => _debugTickets++;

	// Like a debug ticket, these reveals are session-local and never written to the book.
	internal static void DebugRevealForTesting( IGameObject item )
	{
		if ( item.Category == ObjectCategory.Ride && TicketPrice( item ) > 0 )
			DebugRevealed.Add( item.WadPath );
	}

	internal static bool InCatalogue( IGameObject item ) =>
		item.Metadata is { IsSpecial: false, WhichUiType: not 4, ResearchGroup: 0 };

	// Inc 0057cb7b tests the unlock flag initialised by 005cfeb0 and set
	// at 00620042. Research.Group alone cannot hide a completed project.
	// Keep World's lobby and mystery rules separate.
	internal static bool InCatalogue( IGameObject item, LevelLoader loader )
	{
		if ( loader.IsWorldPark )
			return ParkCursorController.IsLandClearingDefinition( item ) || InCatalogue( item ) ||
				item.Metadata is { IsSpecial: false, WhichUiType: not 4 } world &&
				loader.Visitors?.ResearchDone( world.Id ) == true;
		if ( OpenTP.GameFolders.TitleOfLevel( loader.CurrentLevel ) != OpenTP.GameTitle.Inc )
			return InCatalogue( item );
		return item.Metadata is { IsSpecial: false, IsPhotoBooth: false, WhichUiType: not 4 } info &&
			( info.ResearchGroup == 0 || loader.Visitors?.ResearchDone( info.Id ) == true ) &&
			loader.Visitors?.IsAvailable( info ) != false;
	}

	internal static int TicketPrice( IGameObject item ) =>
		Revealed.Contains( item.WadPath ) || DebugRevealed.Contains( item.WadPath ) ? 0 : item.Metadata!.Usage.GoldenTicketCost;

	internal static bool TryReveal( IGameObject item )
	{
		if ( !InCatalogue( item ) || item.Category != ObjectCategory.Ride ) return false;
		int cost = TicketPrice( item );
		if ( cost <= 0 || GoldenTickets < cost ) return false;
		if ( _debugTickets >= cost )
		{
			_debugTickets -= cost;
			return DebugRevealed.Add( item.WadPath );
		}
		return CanSpend && Commit( _book.Spend( cost ), item.WadPath );
	}
}

/// <summary>
/// Island choice and park entry, after the native lobby screen (007a4cd0, 007a7260).
/// Orbit the chosen island, swing in front of its gate, open it, dive and load the park.
/// Evidence and limits: docs/decompile/lobby-rendering.md.
/// </summary>
public sealed partial class LobbyController : Node
{
	public sealed record Island( string Park, string Name, int Id, Vector3 Focus, float Heading, int Cost, Color Sky )
	{
		public int Lightning { get; init; }   // LIGHTNING mask, 0 for none
		public bool Rainy { get; init; }
		public List<Node> GateClips { get; } = new(); // open, close
		public List<Node> IdleClips { get; } = new();
		public Node? Idle;
	}

	private enum State { Orbit, Align, Dive, Loading }

	// The unit of the native camera step is not known. 100 ms matches the pace of the
	// original entry better than the 31 ms scheduler tick.
	private const float TicksPerSecond = LobbyFlyers.UnitsPerSecond;
	// Box the native free camera flies in before settling (007a4320).
	private static readonly Vector3 SkyCentre = new( 500, 75, -500 ), SkyBoxSize = new( 400, 50, 400 );
	private const float ArrivalSeconds = 6f, TravelSeconds = 2.2f, ReturnSeconds = 1.5f;
	private const float AlignStep = 0.05f;     // 0x93ab38
	// The dive fades between these distances from the island's middle: it is black just
	// before the gate, where the inside of the island would show.
	private const float FadeStartRadius = 55f, DarkRadius = 28f;

	private readonly LevelLoader _loader;
	private readonly IReadOnlyList<Island> _islands;
	private readonly float _spinSpeed, _spinRadius, _verticalOffset;
	private readonly float _fov;
	private Camera3D _camera = null!;
	private State _state = State.Orbit;
	private int _selected;
	private float _angle, _radius, _vertical;
	private Vector3 _flightFrom, _lookFrom, _look;
	private float _flight = 1f, _flightSeconds = 1f, _arc;
	private LobbyAtmosphere _atmosphere = null!;

	private WorldLobbyHud? _worldHud;
	private CanvasLayer _hud = null!;
	private Label _name = null!, _keys = null!;
	private ColorRect _fade = null!, _flash = null!;
	private Node3D _floatingKey = null!;
	private Label3D _floatingCount = null!;
	private MusicPlayer _music = null!;
	private readonly ParkPresentationHold _hold = new();
	private double _keyFlash, _time;

	public LobbyController( LevelLoader loader, IReadOnlyList<Island> islands,
		float spinSpeed, float spinRadius, float verticalOffset, float fov )
	{
		_loader = loader;
		_islands = islands;
		_spinSpeed = spinSpeed;
		_spinRadius = spinRadius;
		_verticalOffset = verticalOffset;
		_fov = fov;
		Name = "LobbyController";
	}

	public Camera3D LobbyCamera => _camera;
	public int SelectedId => _islands[_selected].Id;
	public string SelectedPark => _islands[_selected].Park;
	public string Phase => _state.ToString();
	/// <summary>True while the camera is still on its way.</summary>
	public bool Flying => _flight < 1f;
	public LobbyAtmosphere Atmosphere => _atmosphere;

	public void Init()
	{
		_camera = new Camera3D { Name = "LobbyCamera", Far = 4000f, Fov = _fov, KeepAspect = Camera3D.KeepAspectEnum.Width };
		_camera.Fov *= 0.85f; // closer on the chosen island than the original
		AddChild( _camera );
		BuildHud();
		_atmosphere = new LobbyAtmosphere( _islands );
		AddChild( _atmosphere );
		_atmosphere.Init( _camera, _flash );
		_radius = _spinRadius;
		_vertical = _verticalOffset;
	}

	public override void _Ready()
	{
		_hold.Apply( _loader.GetParent() );
		_camera.Current = true;
		_music = new MusicPlayer();
		AddChild( _music );
		// The view flies in from the sky.
		_camera.Position = SkyCentre + new Vector3( (GD.Randf() - 0.5f) * SkyBoxSize.X,
			(GD.Randf() - 0.5f) * SkyBoxSize.Y, (GD.Randf() - 0.5f) * SkyBoxSize.Z );
		_look = SkyCentre with { Y = 20f };
		Select( 0 );
		Fly( ArrivalSeconds, 40f );
	}

	// Carry the view from where it is to wherever the orbit puts it.
	private void Fly( float seconds, float arc )
	{
		_flightFrom = _camera.Position;
		_lookFrom = _look;
		_flight = 0f;
		_flightSeconds = seconds;
		_arc = arc;
	}

	public override void _ExitTree() => _hold.Release();

	/// <summary>Previous or next island, wrapping, only while orbiting (007a62c0, 007a63e0).</summary>
	public void Step( int direction )
	{
		if ( _state == State.Orbit && !AskingToLeave )
		{
			Select( (_selected + direction + _islands.Count) % _islands.Count );
			Fly( TravelSeconds, 25f );
		}
	}

	/// <summary>Enter the chosen park if enough keys are owned.</summary>
	public void Enter()
	{
		if ( AskingToLeave )
		{
			Leave();
			return;
		}
		if ( _state != State.Orbit )
			return;
		if ( LobbyProgress.GoldenKeys < _islands[_selected].Cost )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error3 );
			_keyFlash = 1.5;
			return;
		}
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.ParkEnter );
		_state = State.Align;
	}

	/// <summary>Back to orbiting; a gate already opening closes again (007a7300).
	/// While orbiting, back leaves for the main menu.</summary>
	public bool Cancel()
	{
		if ( _state == State.Loading )
			return false;
		if ( _state == State.Orbit )
		{
			if ( AskingToLeave ) CloseQuestion();
			else AskToLeave();
			return true;
		}
		if ( _state == State.Dive )
		{
			PlayGate( 1 );
			Fly( ReturnSeconds, 0f );
		}
		_state = State.Orbit;
		return true;
	}

	public override void _Input( InputEvent ev )
	{
		if ( ev is not InputEventKey { Pressed: true, Echo: false } key )
			return;
		switch ( key.Keycode )
		{
			case Key.Left: Step( -1 ); break;
			case Key.Right: Step( 1 ); break;
			case Key.Enter or Key.KpEnter: Enter(); break;
			case Key.Escape: Cancel(); break;
			default: return;
		}
		GetViewport().SetInputAsHandled();
	}

	public override void _Process( double delta )
	{
		if ( _islands.Count == 0 )
			return;
		_hold.Apply( _loader.GetParent() );
		_hints.Visible = _state == State.Orbit && !AskingToLeave;
		_time += delta;
		var island = _islands[_selected];
		float ticks = (float)delta * TicksPerSecond;
		float fade = 0f;

		switch ( _state )
		{
			case State.Orbit:
				_angle = Mathf.PosMod( _angle + ticks * _spinSpeed, Mathf.Tau );
				_radius = _spinRadius;
				_vertical = _verticalOffset;
				break;
			case State.Align:
				float left = Mathf.PosMod( _angle - GateAngle( island ), Mathf.Tau );
				float step = ticks * AlignStep;
				if ( left < step * 0.5f || left > Mathf.Tau - step * 0.5f )
				{
					PlayGate( 0 );
					_state = State.Dive;
				}
				else
					_angle = Mathf.PosMod( _angle + (left > Mathf.Pi ? Mathf.Min( step, Mathf.Tau - left ) : -Mathf.Min( step, left )), Mathf.Tau );
				break;
			case State.Dive:
				_angle = GateAngle( island );
				_radius *= Mathf.Pow( 1f - 0.07f, ticks );
				_vertical *= Mathf.Pow( 1f - 0.6f, ticks );
				fade = Mathf.Clamp( (FadeStartRadius - _radius) / (FadeStartRadius - DarkRadius), 0f, 1f );
				if ( _radius < DarkRadius )
				{
					_state = State.Loading;
					_loader.CallDeferred( nameof( LevelLoader.Reload ), island.Park );
				}
				break;
			case State.Loading:
				fade = 1f;
				break;
		}

		var focus = island.Focus;
		var position = focus + new Vector3( Mathf.Sin( _angle ) * _radius, _vertical, Mathf.Cos( _angle ) * _radius );
		_look = focus;
		if ( _flight < 1f )
		{
			_flight = Mathf.Min( 1f, _flight + (float)delta / _flightSeconds );
			float eased = Mathf.SmoothStep( 0f, 1f, _flight );
			position = _flightFrom.Lerp( position, eased ) + Vector3.Up * (Mathf.Sin( eased * Mathf.Pi ) * _arc);
			_look = _lookFrom.Lerp( focus, Mathf.SmoothStep( 0f, 1f, Mathf.Min( 1f, _flight * 1.6f ) ) );
		}
		_camera.GlobalPosition = position;
		_camera.LookAt( _look, Vector3.Up );
		_fade.Color = new Color( 0f, 0f, 0f, fade );

		AnimateIslands( _loader, _islands );
		_keyFlash = Math.Max( 0, _keyFlash - delta );
		bool flash = _keyFlash > 0 && (int)(_keyFlash * 6) % 2 == 0;
		if ( _worldHud != null )
		{
			_worldHud.UpdateKeys( island.Cost, LobbyProgress.GoldenKeys, _state == State.Orbit, flash );
			return;
		}
		// The key lies across the view above the island, its cost beside it.
		var view = _camera.GlobalBasis;
		var above = focus + Vector3.Up * (30f + Mathf.Sin( (float)_time * 2f ) * 1.2f);
		_floatingKey.GlobalBasis = (view * new Basis( Vector3.Back, Mathf.DegToRad( 115f ) )
			* new Basis( Vector3.Up, Mathf.Sin( (float)_time * 1.3f ) * 0.6f )).Scaled( Vector3.One * 1.5f );
		_floatingKey.GlobalPosition = above - view.X * 7f;
		_floatingCount.GlobalPosition = above + view.X * 15f;
		_floatingKey.Visible = _floatingCount.Visible = _state == State.Orbit;
		_floatingCount.Text = $"x{island.Cost}";

		_keys.Text = $"{LobbyProgress.GoldenKeys}×";
		_keys.AddThemeColorOverride( "font_color", flash ? Colors.Red : Colors.White );
	}

	// Camera angle on the gate side. Natively heading + π; with Godot's flipped Z the
	// shipped gate models sit at -heading from their island.
	private static float GateAngle( Island island ) => Mathf.PosMod( -island.Heading, Mathf.Tau );

	private void Select( int index )
	{
		bool changed = index != _selected;
		_selected = index;
		var island = _islands[index];
		if ( _worldHud != null ) _worldHud.Select( island );
		else _name.Text = island.Name;
		_atmosphere.Select( index );
		_music.LoadMusic( $"levels/{island.Park}/Sound/LobbyMusicHD.sdt", island.Park, inBackground: true );
		if ( changed )
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Toggle );
	}

	private void PlayGate( int clip )
	{
		var clips = _islands[_selected].GateClips;
		if ( clip < clips.Count )
			((ILevelLoadInstallerHost)_loader).StartRseCompactAnimation( clips[clip] );
	}

	// An island that finished its idle clip picks one of its two again.
	internal static void AnimateIslands( LevelLoader loader, IReadOnlyList<Island> islands )
	{
		foreach ( var island in islands )
		{
			if ( island.IdleClips.Count == 0 ||
				island.Idle != null && loader.AnimationService.IsAnimationPlaying( island.Idle ) )
				continue;
			island.Idle = island.IdleClips[(int)(GD.Randi() % (uint)island.IdleClips.Count)];
			((ILevelLoadInstallerHost)loader).StartRseCompactAnimation( island.Idle );
		}
	}

	// The lobby data has no key model: a plain golden key is built here.
	private void BuildFloatingKey()
	{
		var gold = new StandardMaterial3D
		{
			AlbedoColor = new Color( 1f, 0.8f, 0.2f ), Metallic = 0.6f, Roughness = 0.3f,
			EmissionEnabled = true, Emission = new Color( 0.45f, 0.32f, 0.02f ),
		};
		_floatingKey = new Node3D { Name = "GoldenKey" };
		AddChild( _floatingKey );
		void Part( Mesh mesh, Vector3 at, Vector3 degrees )
		{
			_floatingKey.AddChild( new MeshInstance3D
			{
				Mesh = mesh, Position = at, RotationDegrees = degrees, MaterialOverride = gold,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			} );
		}
		Part( new TorusMesh { InnerRadius = 1.6f, OuterRadius = 3f }, new Vector3( 0, 3.2f, 0 ), new Vector3( 90, 0, 0 ) );
		Part( new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 8f }, new Vector3( 0, -3.6f, 0 ), Vector3.Zero );
		Part( new BoxMesh { Size = new Vector3( 2.4f, 1.1f, 0.8f ) }, new Vector3( 1.4f, -7f, 0 ), Vector3.Zero );
		Part( new BoxMesh { Size = new Vector3( 1.7f, 1.1f, 0.8f ) }, new Vector3( 1.1f, -4.8f, 0 ), Vector3.Zero );

		var spark = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color( 1f, 0.95f, 0.6f ),
			BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
		};
		_floatingKey.AddChild( new CpuParticles3D
		{
			Amount = 24, Lifetime = 1.2, Mesh = new QuadMesh { Size = new Vector2( 0.5f, 0.5f ), Material = spark },
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 6f,
			Gravity = Vector3.Zero, InitialVelocityMin = 0.2f, InitialVelocityMax = 1.2f, ScaleAmountMin = 0.3f,
		} );

		_floatingCount = new Label3D
		{
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 128, PixelSize = 0.065f,
			Modulate = new Color( 1f, 0.9f, 0.2f ), OutlineSize = 24,
		};
		AddChild( _floatingCount );
	}

	private void BuildHud()
	{
		_hud = new CanvasLayer { Name = "LobbyHud", Layer = 50 };
		AddChild( _hud );
		var screen = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		screen.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		_hud.AddChild( screen );
		// Full-screen effects sit under the rest of the HUD.
		_flash = new ColorRect { Color = new Color( 1, 1, 1, 0 ), MouseFilter = Control.MouseFilterEnum.Ignore };
		_flash.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		screen.AddChild( _flash );

		_fade = new ColorRect { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore };
		_fade.SetAnchorsPreset( Control.LayoutPreset.FullRect );
		screen.AddChild( _fade );

		_worldHud = WorldLobbyHud.Create( _loader, this );
		if ( _worldHud != null )
		{
			screen.AddChild( _worldHud );
			BuildHints( screen );
			return;
		}
		// Legacy mixed installs may have lobby.wad but only Inc's ui.wad.
		BuildFloatingKey();
		Label Text( int size, Color colour, Control.LayoutPreset preset, Rect2 offsets, HorizontalAlignment align )
		{
			var label = new Label { HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
			label.AddThemeFontSizeOverride( "font_size", size );
			label.AddThemeColorOverride( "font_color", colour );
			label.AddThemeColorOverride( "font_outline_color", Colors.Black );
			label.AddThemeConstantOverride( "outline_size", size / 5 );
			screen.AddChild( label );
			label.SetAnchorsPreset( preset );
			label.OffsetLeft = offsets.Position.X; label.OffsetTop = offsets.Position.Y;
			label.OffsetRight = offsets.End.X; label.OffsetBottom = offsets.End.Y;
			return label;
		}
		_name = Text( 120, new Color( 1f, 0.87f, 0.15f ), Control.LayoutPreset.CenterBottom,
			new Rect2( -700, -300, 1400, 170 ), HorizontalAlignment.Center );
		_keys = Text( 64, Colors.White, Control.LayoutPreset.TopRight, new Rect2( -330, 30, 180, 90 ), HorizontalAlignment.Right );

		var icon = new KeyIcon { MouseFilter = Control.MouseFilterEnum.Ignore };
		screen.AddChild( icon );
		icon.SetAnchorsPreset( Control.LayoutPreset.TopRight );
		icon.OffsetLeft = -135; icon.OffsetTop = 30; icon.OffsetRight = -30; icon.OffsetBottom = 120;

		BuildHints( screen );
	}

	private sealed partial class KeyIcon : Control
	{
		public override void _Draw()
		{
			var gold = new Color( 1f, 0.82f, 0.2f );
			var centre = new Vector2( 28, Size.Y / 2 );
			DrawArc( centre, 20, 0, Mathf.Tau, 32, Colors.Black, 16, true );
			DrawArc( centre, 20, 0, Mathf.Tau, 32, gold, 10, true );
			DrawRect( new Rect2( 46, centre.Y - 6, 56, 12 ), gold );
			DrawRect( new Rect2( 74, centre.Y + 6, 9, 16 ), gold );
			DrawRect( new Rect2( 92, centre.Y + 6, 10, 22 ), gold );
		}
	}
}
