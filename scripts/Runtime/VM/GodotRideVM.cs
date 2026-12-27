using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Runtime;
using OpenTP.Simulation.FlyingRides;

/// <summary>
/// Godot-facing wrapper around the shared <see cref="OpenTP.RseMachine"/> runtime.
/// </summary>
public partial class GodotRideVM : Node
{
	[Signal]
	public delegate void ScriptEventEventHandler( int eventType, int param, int value );

	/// <summary>Parsed RSE bytecode to run.</summary>
	internal OpenTP.RseFile? RseData { get; init; }

	/// <summary>Legacy HMP adapter reference; not a native RSE animation backend.</summary>
	internal HmpAnimator? HmpAnim { get; init; }

	/// <summary>Animation controls owned by this ride's level loader.</summary>
	internal ILevelLoadInstallerHost? AnimationHost { get; init; }

	/// <summary>Resource identity and compact poses belonging to this RSE object.</summary>
	internal bool IsCatalogPreview { get; init; }
	internal bool IsObstacle { get; init; }
	internal bool IsCameraPath { get; init; }
	internal bool IsEntranceGate { get; private set; }

	internal void InitializeEntranceGate()
	{
		IsEntranceGate = true;
		// A closed gate shows the last pose of the clip its own script closes with;
		// some static meshes lack it. Scripts with an idle clip then take over.
		if ( RseData != null && GetVar( "VAR_STATUS" ) == 0
			&& OpenTP.RseClips.TryGetGateCloseClip( RseData, out int animationId, out int section )
			&& FindBoundClip( animationId, section ) is {} close )
			AnimationHost?.AnimationService.SeekAnimation( close, 1f );
	}

	// Gates.RSE branches on COMMAND (0 close, 1 open, 2 terminal).
	// STATUS is acknowledged only after WAITANIM / WAIT4ANIM completes.
	internal bool GateOpen => GetVar( "VAR_STATUS" ) != 0;
	internal bool GateBusy => GetVar( "VAR_COMMAND" ) != GetVar( "VAR_STATUS" );
	internal void SetGateOpen( bool open )
	{
		if ( IsEntranceGate && GetVar( "VAR_COMMAND" ) != 2 )
			SetVar( "VAR_COMMAND", open ? 1 : 0 );
	}
	internal string CompactAnimationResourcePath { get; init; } = string.Empty;
	internal IReadOnlyList<Node> CompactAnimationNodes { get; init; } = Array.Empty<Node>();

	/// <summary>Optional proven TOUR handler; engine services and per-script context must be supplied explicitly.</summary>
	internal OpenTP.IRseTourRuntimeHost? TourHost { get; init; }

	private ScienceTourScript? _scienceTour;
	private Func<ScienceTourFlight.Reattachment, ScienceTourFlight.Handles>? _rebindPlane;

	/// <summary>Bind the fixed station after _Ready, before purchase or restore.</summary>
	internal bool BindScienceTour( ScienceTourFlight flight,
		Func<ScienceTourFlight.Reattachment, ScienceTourFlight.Handles> rebind )
	{
		ArgumentNullException.ThrowIfNull( flight );
		ArgumentNullException.ThrowIfNull( rebind );
		if ( _scienceTour != null || TourHost != null || _machine == null || _runtimeHost == null ||
			IsCatalogPreview || AnimationHost is not LevelLoader { CurrentLevel: "science" } level ||
			GetParent() is not Node3D root || root.Name != "tourride" ||
			ScienceTourScript.Bind( _machine, flight, _runtimeHost, () => level.Calendar.CurrentMilliseconds ) is not { } tour )
			return false;
		_machine.ObjectCue -= OnObjectCue;
		_machine.SoundParameter -= OnSoundParameter;
		_scienceTour = tour;
		_rebindPlane = rebind;
		_machine = tour.Machine;
		_machine.ObjectCue += OnObjectCue;
		_machine.SoundParameter += OnSoundParameter;
		return true;
	}

	// LevelLoader supplies the registered script counter and the current speed
	// setting. Flight movement is a separate, even-tick park callback.
	internal void StepScienceTour( int scriptCounter, int speed )
	{
		if ( _scienceTour == null || AnimationHost is LevelLoader { HoldingRestoredFrame: true } ) return;
		_runtimeHost!.StartQueuedLoop();
		_scienceTour.Step( scriptCounter, speed );
	}

	/// <summary>Maximum number of instructions to execute per _Process call.</summary>
	[Export]
	public int MaxStepsPerTick { get; set; } = 64;

	private GodotRseRuntimeHost? _runtimeHost;
	private OpenTP.RseMachine? _machine;

	public override void _Ready()
	{
		if ( RseData == null )
			return;

		_runtimeHost = new GodotRseRuntimeHost( this );
		_machine = CreateMachine();
		IsJurassicScript = !IsCatalogPreview && AnimationHost is LevelLoader { IsWorldPark: true, CurrentLevel: "jungle" } &&
			CompactAnimationResourcePath.Equals( "levels/jungle/rides/tourride", StringComparison.OrdinalIgnoreCase ) &&
			_machine.Capture().ProgramId == WorldTourFlight.ProgramId;
		if (GetParent() is Node3D parent)
			_particles = RseParticles.Attach(parent, CompactAnimationResourcePath, _machine.Program);
		if (_particles is { PivotIndex: -1 } && AnimationHost is LevelLoader loader)
			loader.BindRseParticles(CompactAnimationNodes, _particles);
		_machine.ObjectCue += OnObjectCue;
		_machine.SoundParameter += OnSoundParameter;
		if ( !IsCatalogPreview && AnimationHost is LevelLoader { ParkAudio: { } bank } && GetParent() is Node3D root )
		{
			var sounds = _sounds = new ParkSoundEmitter { Name = "ParkSounds", Bank = bank };
			root.AddChild( sounds );
			ObstaclePresentationActive += active => sounds.Cinematic = active;
			ScriptEvent += sounds.OneShot;
		}

		if ( OS.IsStdOutVerbose() )
			GD.Print(
				$"[GodotRideVM] '{Name}' ready: {_machine.Program.Instructions.Count} instructions, " +
				$"{Math.Max( 1, RseData.VariableCount )} vars, strings=[{string.Join( ",", RseData.Strings )}]" );
	}

	/// <summary>Takes a vehicle off the park: hidden and not running until called.</summary>
	internal void SendAway()
	{
		ProcessMode = ProcessModeEnum.Disabled;
		_sounds?.StopAll();
		_particles?.Stop();
		if ( GetParent() is Node3D body )
			body.Visible = false;
	}

	/// <summary>A new vehicle: its script starts over, with the arrival.</summary>
	internal void Call()
	{
		if ( RseData == null || _runtimeHost == null )
			return;
		NewMachine( transport: true );
		ProcessMode = ProcessModeEnum.Inherit;
		if ( GetParent() is Node3D body )
			body.Visible = true;
	}

	private bool _needsParkRandom;

	private OpenTP.RseMachine CreateMachine()
	{
		var machine = new OpenTP.RseMachine( RseData!, _runtimeHost!, TourHost );
		// Insecticide and Hover Bot Havoc wait for child[1] to acknowledge
		// parent[17]. Each child plays clips on its own ride's model.
		if ( AnimationHost is LevelLoader { IsWorldPark: true } park )
		{
			var resource = CompactAnimationResourcePath;
			if ( resource.Equals( "levels/hallow/rides/bug", StringComparison.OrdinalIgnoreCase ) )
				BindDoors( 12, "BUGFX.RSE" ); // Bug.RSE word 20
			else if ( resource.Equals( "levels/space/rides/hoverbot", StringComparison.OrdinalIgnoreCase ) )
				BindDoors( 9, "HOVBOTFX.RSE" ); // hoverbot.RSE word 15, polls at 68, 132, 144, 261.

			void BindDoors( int offset, string script )
			{
				if ( string.Equals( RseData!.PoolName( offset ), script, StringComparison.OrdinalIgnoreCase ) &&
					park.LoadWorldRideDoors( resource, script ) is { } doors )
					machine.BindCompanion( offset, new OpenTP.RseMachine( doors, _runtimeHost! ) );
			}
		}
		if ( !IsCatalogPreview && AnimationHost is LevelLoader loader )
		{
			machine.BindParkClock( () => loader.Calendar.CurrentMilliseconds );
			// A fixed site can enter the tree before ParkVisitors owns the map cell.
			_needsParkRandom = !loader.IsWorldPark &&
				CompactAnimationResourcePath.Contains( "/rides/", StringComparison.OrdinalIgnoreCase ) &&
				machine.Program.Instructions.Any( op => op.Opcode == OpenTP.RseOpcode.RAND );
			BindParkRandomIfReady( machine );
		}
		return machine;
	}

	private void BindParkRandomIfReady( OpenTP.RseMachine machine )
	{
		if ( !_needsParkRandom || AnimationHost is not LevelLoader { Visitors: not null } loader ) return;
		// The same loader can replace Visitors while switching parks.
		machine.BindParkRandom( () => loader.Visitors!.MapRandom.Next() );
		_needsParkRandom = false;
	}

	private void NewMachine( bool transport = false )
	{
		_machine = CreateMachine();
		_particles?.Stop();
		_sounds?.StopAll();
		_machine.ObjectCue += OnObjectCue;
		_machine.SoundParameter += OnSoundParameter;
		// tp.exe 0051a59b and Game.exe 0064ff0a start a fresh transport in phase 1.
		// The separate var[0] trigger resumes an existing script. Sending it here
		// would release the seaplane and ferry before their passengers get off.
		if ( transport ) _machine.SetVar( 1, 1 );
		// Let init writes run before delivering a command.
		_machine.Advance( 0, MaxStepsPerTick );
	}

	private void OnSoundParameter( int slot, int parameter, int value )
		=> _sounds?.SetParameter( slot, parameter, value );

	private void OnObjectCue( OpenTP.RseOpcode op, int kind, int node, int id, int slot )
	{
		if (op == OpenTP.RseOpcode.ADDOBJ)
		{
			if (!_skipping) _particles?.Cue(kind,node,id,slot);
		}
		else _particles?.Stop(slot,op == OpenTP.RseOpcode.FADEOBJ);
		if ( !_skipping || op != OpenTP.RseOpcode.ADDOBJ )
			_sounds?.ObjectCue( op, kind, node, id, slot );
	}

	private Node? _previousMovement;
	internal event Action<bool>? ObstaclePresentationActive;
	private bool _opening;
	private bool _entering;
	internal bool HoldingObstacleCamera => _opening;
	private bool _skipping;
	private bool _siteReady;
	/// <summary>Whether the presentation on screen only erects the works site.</summary>
	internal bool SettingUp { get; private set; }
	internal bool SiteReady => _siteReady;
	/// <summary>Whether the obstacle has been asked to clear.</summary>
	internal bool Solved { get; private set; }
	private ParkSoundEmitter? _sounds;
	private RseParticles? _particles;
	internal RseParticles? IntroParticles => _particles;
	internal void EndIntroParticles() => _particles?.EndIntro();

	public override void _Process( double delta )
	{
		if ( IsJurassicScript )
		{
			if ( AnimationHost is LevelLoader world ) _drawBirds?.Invoke( world.HoldingRestoredFrame );
			return;
		}
		if ( _scienceTour != null )
		{
			// Only the visual interpolation is frame driven. The RSE is on the park clock.
			if ( AnimationHost is LevelLoader park ) park.DrawScienceFlight( park.HoldingRestoredFrame );
			return;
		}
		if ( IsCatalogPreview && !GameOptions.AnimateMenus ) return;
		if ( !IsCatalogPreview && AnimationHost is LevelLoader { HoldingRestoredFrame: true } ) return;
		AdvancePresentation( delta );
		// Once the last shot ends, consume off-camera pose changes in this frame.
		// A new shot (including the second part of a two-stage obstacle) still plays.
		if ( _opening && !_entering && AnimationHost is LevelLoader loader && loader.WaitingForObstacleExit(this) )
			FinishPresentation(loader, false);
	}

	private void AdvancePresentation( double delta )
	{
		if ( _needsParkRandom && _machine != null ) BindParkRandomIfReady( _machine );
		_runtimeHost?.UpdateRideChannel();
		_runtimeHost?.StartQueuedLoop();
		_machine?.Advance( delta, MaxStepsPerTick );
		_machine?.ActiveCompanion?.Advance( delta, MaxStepsPerTick );
		_runtimeHost?.PublishRideSpeed();
		if ( !_opening || _machine == null || _runtimeHost == null || _runtimeHost.IsMoving ) return;
		if ( _entering && GetVar( "VAR_ACN" ) != 0 && GetVar( "VAR_ATV" ) == 0 )
		{
			_entering = false;
			if ( SettingUp )
			{
				// The site stands until the mission is met.
				_siteReady = true;
				_opening = false;
				ObstaclePresentationActive?.Invoke( false );
				SettingUp = false;
				if ( AnimationHost is LevelLoader host ) host.ReturnFromObstacle( this );
				return;
			}
			SetVar( "VAR_ACN", 0 );
			SetVar( "VAR_ATV", 2 );
			_machine.Advance( 0, MaxStepsPerTick );
		}
		if ( !_entering && _machine.SliceBlocked &&
			GetVar( IsActivationScript ? "VAR_ACN" : "VAR_OBSTACLEFLAG" ) != 0 )
		{
			_opening = false;
			ObstaclePresentationActive?.Invoke( false );
			if ( AnimationHost is LevelLoader loader ) loader.ReturnFromObstacle(this);
		}
	}

	public override void _Input( InputEvent input )
	{
		if ( !_opening || input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } ||
			_machine == null || AnimationHost is not LevelLoader loader ) return;
		GetViewport().SetInputAsHandled();
		FinishPresentation(loader, true);
	}

	private void FinishPresentation(LevelLoader loader, bool skip)
	{
		// Advance only this presentation script. Let its branches choose the
		// final movement, including any WAITANIM after the camera ends.
		if (skip)
		{
			_particles?.Stop();
			_sounds?.StopAll();
		}
		_skipping = true;
		try
		{
			for ( int step = 0; _opening && step < 1024; step++ )
			{
				loader.FinishObstacleClips( CompactAnimationNodes );
				AdvancePresentation( _machine!.WaitRemainingMilliseconds / 1000.0 );
				if (!skip && !loader.WaitingForObstacleExit(this)) break;
			}
			if ( _opening && (skip || loader.WaitingForObstacleExit(this)) ) GD.PushWarning( $"Obstacle script {Name} did not reach its final state" );
		}
		finally { _skipping = false; }
	}

	/// <summary>Set a variable by index (e.g. to send COMMAND to the script).</summary>
	public void SetVar( int index, int value )
	{
		_machine?.SetVar( index, value );
	}

	public bool HasVar( string name ) => _machine?.HasVar( name ) == true;

	/// <summary>The value of a script variable, or zero when the script has none of that name.</summary>
	public int GetVarByName( string name ) => GetVar( name );

	/// <summary>Where the script has a person bouncing: see <see cref="OpenTP.RseMachine.TryGetBouncer"/>.</summary>
	internal bool TryGetBouncer( int person, out Vector3 node, out float floor, out long milliseconds )
	{
		node = default;
		floor = 0;
		milliseconds = 0;
		if ( _machine == null || _runtimeHost == null || GetParent() is not Node3D attraction ||
			 !_machine.TryGetBouncer( person, out int number, out milliseconds ) ||
			 !_runtimeHost.TryGetNode( 0x800, number, out var local ) )
			return false;

		// Nodes are placed from a footprint corner; the loader moved the meshes with them.
		local += _runtimeHost.Recentring;
		node = attraction.GlobalTransform * new Vector3( local.X, local.Y, -local.Z );
		floor = attraction.GlobalPosition.Y + _machine.BounceBase;
		return true;
	}

	/// <summary>
	/// Whether every way the script takes people on is one the machine carries out:
	/// including the photo booth, a bound Science plane and supported arenas.
	/// </summary>
	internal bool TakesPassengers
	{
		get
		{
			if ( _machine == null )
				return false;
			var bounces = false;
			var arena = AnimationHost is LevelLoader loader && GetParent() is Node3D root && loader.HasArena( root );
			foreach ( var instruction in _machine.Program.Instructions )
			{
				if ( instruction.Opcode == OpenTP.RseOpcode.TOUR )
				{
					if ( _scienceTour == null && _worldTour == null ) return false;
					bounces = true;
				}
				if ( instruction.Opcode == OpenTP.RseOpcode.LIMBO )
				{
					// Only the photo booth's ten-slot LIMBO script has been
					// verified here. Keep unrelated rides on their own route.
					if ( !CompactAnimationResourcePath.EndsWith( "/upgrades/fotobth", StringComparison.OrdinalIgnoreCase ) )
						return false;
					bounces = true;
				}
				if ( instruction.Opcode == OpenTP.RseOpcode.COAST || instruction.Opcode == OpenTP.RseOpcode.BUMP && !arena )
					return false;
				// ADDHEAD only draws the rider.
				bounces |= instruction.Opcode is OpenTP.RseOpcode.BOUNCE or OpenTP.RseOpcode.WALKON
					or OpenTP.RseOpcode.ADDHEAD or OpenTP.RseOpcode.BUMP;
			}

			// World 3106 has no WALKON or ADDHEAD. slide.RSE 66..78
			// consumes LETMEON itself and stores the ID while clip 5 plays.
			// Words 97..107 wait for a free exit slot, then return that ID
			// to tp.exe 004e1426..004e14cb. The existing VM executes both copies.
			return bounces || AnimationHost is LevelLoader { IsWorldPark: true } &&
				CompactAnimationResourcePath.Equals( "levels/space/rides/slide", StringComparison.OrdinalIgnoreCase ) &&
				_machine.Program.Source.VariableNames is ["VAR_LETMEON", "VAR_LETMEOFF", .., "VAR_PEEPID"];
		}
	}

	public bool SetVar( string name, int value )
	{
		return _machine?.SetVar( name, value ) == true;
	}

	/// <summary>Requests the script's standard obstacle-open command without triggering its sidecar clips directly.</summary>
	public bool RequestOpen()
	{
		SetMeta( "dbg_rse_request_open", Name.ToString() );
		if ( _machine == null || RseData == null || _runtimeHost == null ) return false;
		// NS2WWgate.RSE initialises TRIG, OPN and FLAG to zero before
		// its first ENDSLICE. On a cold restore ShowOpened may run before
		// _Process. Deliver the command after those writes, as in NewMachine.
		if ( _machine.InstructionPointer == 0 && GetParent().HasMeta( "gate_to" ) && HasVar( "VAR_OBSTACLETRIG" ) )
			_machine.Advance( 0, MaxStepsPerTick );
		// An opened bridge can be walked across.
		if ( IsObstacle && !SettingUp ) GetParent()?.SetMeta( "obstacle_open", true );
		if ( IsActivationScript || HasVar( "VAR_OBSTACLETRIG" ) )
		{
			if ( _opening || _runtimeHost.IsMoving ) return true;
			// The clearing starts from the site: what the raising put up is still there.
			if ( !_siteReady )
				_previousMovement = null;
			// A completed obstacle often ends in an infinite ENDSLICE loop.
			// Replaying its presentation needs a fresh script and local clock.
			// A site left standing has answered its first command and waits for the next.
			if ( _siteReady )
				SetVar( "VAR_ACN", 0 );
			else if ( GetVar( "VAR_ACN" ) != 0 || GetVar( "VAR_OBSTACLEFLAG" ) != 0 )
			{
				NewMachine();
				_siteReady = false;
			}
			if ( IsActivationScript )
			{
				// Ask the script to erect the site before requesting deployment.
				// Its acknowledgement ends the first phase, not the whole sequence.
				int index = Array.FindIndex( VariableNames, n => n.Equals( "VAR_ATV", StringComparison.OrdinalIgnoreCase ) );
				bool HasCommand( int command ) => _machine.Program.Instructions.Any( op => op.Opcode == OpenTP.RseOpcode.CMP &&
					op.Operands is [{ Kind: OpenTP.RseOperandKind.Variable, Value: var variable },
						{ Kind: OpenTP.RseOperandKind.Literal, Value: var value }] && variable == index && value == command );
				if ( !HasCommand( 2 ) ) return false;
				_entering = !_siteReady && IsObstacle && HasCommand( 1 ) && FindBoundClip( 5, 0 ) != null;
				if ( SettingUp && !_entering ) return false;
				Solved |= !SettingUp;
				_opening = IsObstacle;
				if ( _opening ) ObstaclePresentationActive?.Invoke( true );
				return SetVar( "VAR_ATV", _entering ? 1 : 2 );
			}
		}

		// Only an activation script has a works site of its own.
		if ( SettingUp ) return false;
		Solved = true;
		var assignments = OpenTP.Simulation.Animation.RseObstacleOpenCommand.BuildAssignments( VariableNames );
		if ( assignments.Count == 0 )
		{
			if ( VariableNames.Length == 0 ) return false;
			SetVar( 0, 1 );
			return true;
		}

		// Camera flights run the same trigger script, so Escape skips them too.
		_opening = (IsObstacle || IsCameraPath) && HasVar( "VAR_OBSTACLETRIG" );
		if ( _opening ) ObstaclePresentationActive?.Invoke( true );
		foreach ( var assignment in assignments )
			SetVar( assignment.Name, assignment.Value );
		return true;
	}

	/// <summary>Erects the works site and leaves the obstacle standing; false when the script has none.</summary>
	internal bool RequestSetup()
	{
		if ( !IsObstacle || !IsActivationScript || _siteReady || Solved || _opening ) return false;
		SettingUp = true;
		bool started = RequestOpen() && _opening;
		if ( !started ) SettingUp = false;
		return started;
	}

	/// <summary>Runs what is left of the presentation at once, unseen and unheard.</summary>
	internal void SkipPresentation()
	{
		if ( _opening && AnimationHost is LevelLoader loader )
			FinishPresentation( loader, true );
	}

	/// <summary>An obstacle opened earlier: straight to the end of its script, unseen and unheard.</summary>
	internal bool ShowOpened()
	{
		if ( AnimationHost is not LevelLoader loader || !RequestOpen() )
			return false;
		if ( _opening )
			FinishPresentation( loader, true );
		return true;
	}

	private bool IsActivationScript => HasVar( "VAR_ATV" ) && HasVar( "VAR_ACN" );

	private Node? FindBoundClip( int animationId, int section )
	{
		string stem = System.IO.Path.GetFileName( CompactAnimationResourcePath.Replace( '\\', '/' ) );
		return OpenTP.RseClips.FileNames( stem, animationId, section )
			.Select( name => CompactAnimationNodes.FirstOrDefault( n => n.HasMeta( "dbg_anim_file" ) &&
				n.GetMeta( "dbg_anim_file" ).AsString().Equals( name, StringComparison.OrdinalIgnoreCase ) ) )
			.FirstOrDefault( clip => clip != null );
	}

	/// <summary>A special ride stays in its unbuilt state until its script's VAR_SPECIAL is set.</summary>
	internal bool IsUnbuiltSpecial => HasVar( "VAR_SPECIAL" ) && GetVar( "VAR_SPECIAL" ) == 0;

	internal void BuildSpecial()
	{
		int index = RseData == null ? -1 : Array.IndexOf( RseData.VariableNames, "VAR_SPECIAL" );
		if ( index >= 0 ) SetVar( index, 1 );
	}

	/// <summary>Read a variable by index.</summary>
	public int GetVar( int index )
		=> _machine?.GetVar( index ) ?? 0;

	public int GetVar( string name, int defaultValue = 0 )
	{
		return _machine?.GetVar( name, defaultValue ) ?? defaultValue;
	}

	/// <summary>Variable names from the RSE string table.</summary>
	public string[] VariableNames => RseData?.VariableNames ?? System.Array.Empty<string>();

	private sealed partial class GodotRseRuntimeHost : OpenTP.IRseRuntimeHost
	{
		private readonly GodotRideVM _owner;
		private static readonly HashSet<string> _reportedUnconnectedAnimationRequests = new();
		// One clip per animation channel; channel-less requests use channel 0.
		private readonly Dictionary<int, Node> _channels = new();
		private Node? _activeCompactAnimation => Clip( 0 );
		private bool _requested;
		private bool _looping;
		private (int Id, int Section, int Channel)? _queuedLoop;
		private uint? _carpetIdleDeadline;

		public GodotRseRuntimeHost( GodotRideVM owner )
		{
			_owner = owner;
		}

		private OpenTP.ModelFile? _nodes;
		private byte[]? _nodeBytes;
		private bool _nodesRead;

		public float WalkNodeDistance( int fromNode, int fromKind, int toNode, int toKind )
			=> TryGetNode( (uint)fromKind, fromNode, out var from ) && TryGetNode( (uint)toKind, toNode, out var to )
				? System.Numerics.Vector3.Distance( from, to ) : 0;

		public System.Numerics.Vector3 Recentring
			=> _nodes == null ? default : OpenTP.ModelTransformComposer.FootprintRecentering( _nodes.Meshes );

		/// <summary>The rest position of a numbered node of the attraction's model.</summary>
		public int? Bump( int command, int value )
			=> _owner.AnimationHost is LevelLoader loader && _owner.GetParent() is Node3D root
				? loader.Bump( root, command, value ) : null;

		public bool TryGetNode( uint kind, int number, out System.Numerics.Vector3 position )
		{
			if ( !_nodesRead )
			{
				_nodesRead = true;
				var resource = _owner.CompactAnimationResourcePath;
				var path = $"{resource}.wad/{System.IO.Path.GetFileName( resource ).ToLowerInvariant()}.MD2";
				if ( OpenTP.Common.GlobalNamespace.FileSystem.FileExists( path ) )
				{
					_nodeBytes = OpenTP.Common.GlobalNamespace.FileSystem.ReadAllBytes( path );
					_nodes = new OpenTP.ModelFile( new System.IO.MemoryStream( _nodeBytes ) );
				}
			}

			position = default;
			return _nodes != null && _nodes.TryGetMarker( _nodeBytes!, kind, number, out position );
		}

		public bool IsAnimationBusy
		{
			get
			{
				// Old saves could be waiting forever at carpet.RSE word 92 with
				// the loading loop still running. Reissue that missing request once
				// on the first live poll, preserving the original T0 snapshot.
				if ( _carpetIdleDeadline == null && _looping && _owner._machine?.IsWaitingForAnimation == true &&
					IsCarpetIdleWait() ) StartCarpetIdleWait();
				if ( _carpetIdleDeadline is uint deadline )
				{
					if ( RideTime < deadline ) return true;
					_carpetIdleDeadline = null;
					return false;
				}
				if ( _rideChannel != null )
					return _rideChannel.Waiting( RideTime );
				var anim = _owner.HmpAnim;
				bool hmpBusy = anim != null && (
					anim.CurrentState == HmpAnimator.HmpState.Opening ||
					anim.CurrentState == HmpAnimator.HmpState.Closing );
				bool compactBusy = _activeCompactAnimation != null
					&& _owner.AnimationHost?.IsRseCompactAnimationPlaying( _activeCompactAnimation ) == true;
				return hmpBusy || compactBusy;
			}
		}

		// An idle loop keeps the channel busy for the script, but is not a movement
		// the engine has to wait for.
		public bool IsMoving => IsAnimationBusy && !_looping;

		private bool IsBuilding
			=> _owner.FindBoundClip( 0, 0 ) is {} build
				&& _owner.AnimationHost?.IsRseCompactAnimationPlaying( build ) == true;

		public void StartQueuedLoop()
		{
			if ( _queuedLoop is not {} next || IsBuilding )
				return;
			_queuedLoop = null;
			LoopAnimation( next.Id, next.Section, next.Channel );
		}

		public int RequestedAnimationMilliseconds { get; private set; }

		public void FinishAnimationLoop()
		{
			if ( _activeCompactAnimation != null && GodotObject.IsInstanceValid( _activeCompactAnimation ) )
				_owner.AnimationHost?.FinishRseCompactAnimationLoop( _activeCompactAnimation );
		}

		private static int Slot( int channel ) => Math.Max( channel, 0 );

		private Node? Clip( int channel )
			=> _channels.TryGetValue( Slot( channel ), out var clip ) && GodotObject.IsInstanceValid( clip ) ? clip : null;

		private void Occupy( int channel, Node clip )
		{
			var released = Clip( channel );
			_channels[Slot( channel )] = clip;
			if ( _channels.Count > 1 && _owner.AnimationHost is LevelLoader loader )
				loader.SetAnimationChannels( _channels.Values, released );
		}

		// GETANIM: -1 when idle (game checks bit 2 of slot state; 0xc=idle has bit 2 set).
		public int GetAnimationState( int animationId, int channel )
		{
			var anim = _owner.HmpAnim;
			if ( anim == null )
				return Clip( channel ) is {} clip && _owner.AnimationHost?.IsRseCompactAnimationPlaying( clip ) == true ? 1 : -1;
			if ( anim.CurrentState == HmpAnimator.HmpState.Idle )
				return -1;

			return anim.CurrentState switch
			{
				HmpAnimator.HmpState.Opening => 1,
				HmpAnimator.HmpState.Closing => 0,
				HmpAnimator.HmpState.Held    => 2,
				_                            => -1,
			};
		}

		public void EmitEvent( int eventType, int param, int value, bool isExtended )
		{
			if (!_owner._skipping) _owner._particles?.Cue(eventType,param,value);
			if ( !_owner._skipping ) _owner.EmitSignal( SignalName.ScriptEvent, eventType, param, value );
		}

		public void FlushAnimation( int animationId, int channel )
		{
			_owner.HmpAnim?.LoopSection( 2 );
		}

		public void LoopAnimation( int animationId, int section, int channel )
		{
			_owner.SetMeta( "dbg_rse_last_loop", $"{animationId}|{section}|{channel}|{_owner.CompactAnimationResourcePath}" );
			if ( _owner.HmpAnim != null )
			{
				_owner.HmpAnim.LoopSection( section );
				return;
			}

			// The game queues a loop request behind the clip in progress (006a8045
			// does not ask for an immediate change), so it never cuts construction.
			if ( animationId != 0 && Slot( channel ) == 0 && IsBuilding )
			{
				_queuedLoop = (animationId, section, channel);
				return;
			}

			_requested = true;
			if ( TryRideRequest( animationId, section, channel, true ) ) return;
			Node? metadataNode = _owner.FindBoundClip( animationId, section );
			string companionFile = metadataNode?.GetMeta( "dbg_anim_file" ).AsString() ?? string.Empty;
			var animationHost = _owner.AnimationHost;
			if ( metadataNode == null || animationHost == null
				|| !animationHost.AnimationService.CanControlAnimation( metadataNode ) )
			{
				ReportUnconnectedAnimationRequest( animationId, section, 0, channel );
				return;
			}

			StopReplacedCompactAnimation( metadataNode, companionFile, channel );
			// The loop an obstacle waits in keeps what its last movement put up: the works site.
			if ( _owner.IsObstacle && animationHost is LevelLoader movement && Slot( channel ) == 0 )
			{
				movement.PrepareMovement( metadataNode, _owner._previousMovement );
				movement.HoldRaised( metadataNode, _owner._previousMovement );
			}
			if ( !animationHost.LoopRseCompactAnimation( metadataNode ) )
			{
				ReportUnconnectedAnimationRequest( animationId, section, 0, channel );
				return;
			}

			Occupy( channel, metadataNode );
			if ( Slot( channel ) == 0 )
				_looping = true;
		}

		// Inc carpet.wad contains carpetl (loading), but no carpeti or carpeti1.
		// At an empty departure, waiting for the old loop instead of the native
		// request deadline leaves VAR_RUNNING set and stops admission at 005e56e3.
		private bool IsCarpetIdleWait()
			=> !_owner.IsCatalogPreview && _owner.AnimationHost is LevelLoader &&
				_owner.CompactAnimationResourcePath.Equals( "levels/arabian/rides/carpet", StringComparison.OrdinalIgnoreCase ) &&
				_owner._machine is { InstructionPointer: > 0 } vm &&
				vm.InstructionPointer <= vm.Program.Instructions.Count && vm.Program.Source.Words.Length > 94 &&
				vm.Program.Instructions[vm.InstructionPointer - 1] is { Opcode: OpenTP.RseOpcode.WAITANIM, WordOffset: 92 } &&
				vm.Program.Source.Words[93] == 2 && vm.Program.Source.Words[94] == 0 &&
				_owner.FindBoundClip( 2, 0 ) == null;

		private void StartCarpetIdleWait()
		{
			var loader = (LevelLoader)_owner.AnimationHost!;
			var root = (Node3D)_owner.GetParent();
			int speed = loader.Visitors?.SpeedOf( root ) ??
				loader.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata?.Upgrades.FirstOrDefault()?.InitSpeed
				?? throw new System.IO.InvalidDataException( "Missing Magic Carpet speed." );
			int ticks = 0;
			float progress = 0;
			if ( Clip( 0 ) is {} clip && loader.CaptureClip( clip, 0, 0 ) is { Playing: true } active )
			{
				ticks = clip.GetMeta( "section_ticks", 0 ).AsInt32();
				double tickMs = clip.GetMeta( "dbg_anim_tick_ms" ).AsDouble();
				progress = (float)Math.Min( ticks, OpenTP.Simulation.Animation.CompactTransformTimebase
					.ElapsedMillisecondsToTicks( active.Elapsed, tickMs ) );
				// 004dfcd9 consumes the queued section before the old loop repeats.
				FinishAnimationLoop();
			}
			_requested = true;
			_queuedLoop = null;
			_looping = false;
			_carpetIdleDeadline = OpenTP.Simulation.Animation.NativeRideChannel.MissingSectionDeadline(
				RideTime, speed, ticks, progress );
		}

		public void RequestWaitAnimation( int animationId, int section, int channel )
		{
			if ( animationId == 2 && section == 0 && channel == -1 && IsCarpetIdleWait() )
			{
				StartCarpetIdleWait();
				return;
			}
			// A script that opens by waiting for construction refers to the one its
			// placement started. Wait for it; a level-load object is already built.
			// A later request, such as a special ride's, plays the construction.
			if ( !_requested && animationId == 0 && channel == -1 )
			{
				_requested = true;
				var build = _owner.FindBoundClip( animationId, section );
				if ( build != null && _owner.AnimationHost?.IsRseCompactAnimationPlaying( build ) == true )
					Occupy( 0, build );
				return;
			}
			if ( TryRideRequest( animationId, section, channel, false ) ) return;
			TriggerAnimation( animationId, section, 0, channel );
		}

		public void TriggerAnimation( int animationId, int segment, int direction, int channel )
		{
			_requested = true;
			_queuedLoop = null;
			_owner.SetMeta( "dbg_rse_last_trigger", $"{animationId}|{segment}|{direction}|{channel}|{_owner.CompactAnimationResourcePath}" );
			RequestedAnimationMilliseconds = 0;
			Node? metadataNode = _owner.FindBoundClip( animationId, segment );
			string companionFile = metadataNode?.GetMeta( "dbg_anim_file" ).AsString() ?? string.Empty;
			var animationHost = _owner.AnimationHost;
			if ( metadataNode == null || animationHost == null
				|| !animationHost.AnimationService.CanControlAnimation( metadataNode ) )
			{
				ReportUnconnectedAnimationRequest( animationId, segment, direction, channel );
				return;
			}

			StopReplacedCompactAnimation( metadataNode, companionFile, channel );
			if ( animationHost is LevelLoader loader )
			{
				loader.PrepareMovement( metadataNode, Slot( channel ) == 0 ? _owner._previousMovement : Clip( channel ) );
				if ( _owner.IsObstacle && Slot( channel ) == 0 )
					loader.HoldRaised( metadataNode, _owner._previousMovement );
			}
			if ( !animationHost.StartRseCompactAnimation( metadataNode ) )
			{
				ReportUnconnectedAnimationRequest( animationId, segment, direction, channel );
				return;
			}

			Occupy( channel, metadataNode );
			if ( Slot( channel ) == 0 )
			{
				_owner._previousMovement = metadataNode;
				_looping = false;
			}
			RequestedAnimationMilliseconds = ClipMilliseconds( metadataNode );
		}

		private static int ClipMilliseconds( Node clip )
			=> clip.GetMeta( "dbg_anim_kind", "" ).AsString() == "transform"
				? (int)( clip.GetMeta( "dbg_anim_display_frames", 0 ).AsInt32() * clip.GetMeta( "dbg_anim_tick_ms", 0 ).AsDouble() )
				: clip.GetMeta( "dbg_anim_frames", 0 ).AsInt32() * clip.GetMeta( "dbg_anim_frame_ms", 0 ).AsInt32();

		private void StopReplacedCompactAnimation( Node selectedNode, string requestedCompanion, int channel )
		{
			var animationHost = _owner.AnimationHost;
			if ( animationHost == null )
				return;

			var activeNodes = new List<(Node Node, string Companion)>();
			if ( Clip( channel ) is {} current )
				AddIfPlaying( current );
			foreach ( Node candidate in _owner.CompactAnimationNodes )
				AddIfPlaying( candidate );

			var replacedCompanions = new HashSet<string>(
				OpenTP.Simulation.Animation.RseCompactAnimationSelectionCore.GetReplacedCompanions(
					activeNodes.Select( active => active.Companion ), requestedCompanion ),
				StringComparer.OrdinalIgnoreCase );
			_owner.SetMeta( "dbg_rse_replacement_probe",
				$"requested={requestedCompanion}|active={string.Join( ",", activeNodes.Select( active => active.Companion ) )}|replace={string.Join( ",", replacedCompanions )}" );
			var stoppedCompanions = new List<string>();
			foreach ( var active in activeNodes )
			{
				if ( !replacedCompanions.Contains( active.Companion ) )
					continue;

				animationHost.AnimationService.StopAnimation( active.Node );
				stoppedCompanions.Add( $"{active.Companion}:{animationHost.AnimationService.IsAnimationPlaying( active.Node )}" );
			}
			_owner.SetMeta( "dbg_rse_replacement_stopped", string.Join( ",", stoppedCompanions ) );

			void AddIfPlaying( Node candidate )
			{
				if ( !GodotObject.IsInstanceValid( candidate )
					|| ReferenceEquals( candidate, selectedNode )
					|| _channels.Any( other => other.Key != Slot( channel ) && ReferenceEquals( other.Value, candidate ) )
					|| !animationHost.AnimationService.IsAnimationPlaying( candidate ) )
				{
					return;
				}

				string companion = candidate.HasMeta( "dbg_anim_file" )
					? candidate.GetMeta( "dbg_anim_file" ).AsString()
					: candidate.Name;
				activeNodes.Add( ( candidate, companion ) );
			}
		}

		private void ReportUnconnectedAnimationRequest( int animationId, int section, int operand3, int channel )
		{
			if ( !_reportedUnconnectedAnimationRequests.Add( $"{_owner.CompactAnimationResourcePath}|{animationId}|{section}|{channel}" ) )
				return;

			GD.PushWarning(
				$"[GodotRideVM] RSE animation request ({animationId}, {section}, operand3={operand3}, channel={channel}) " +
				$"has no verified compact-animation route and was ignored ({_owner.CompactAnimationResourcePath})." );
		}
	}
}
