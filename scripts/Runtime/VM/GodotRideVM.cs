using Godot;

/// <summary>
/// Godot-facing wrapper around the shared <see cref="OpenTP.RseMachine"/> runtime.
/// </summary>
public partial class GodotRideVM : Node
{
	[Signal]
	public delegate void ScriptEventEventHandler( int eventType, int param, int value );

	/// <summary>Parsed RSE bytecode to run.</summary>
	internal OpenTP.RseFile? RseData { get; init; }

	/// <summary>HmpAnimator to drive when TRIGANIM / FLUSHANIM fire.</summary>
	internal HmpAnimator? HmpAnim { get; init; }

	/// <summary>Optional proven TOUR handler; engine services and per-script context must be supplied explicitly.</summary>
	internal OpenTP.IRseTourRuntimeHost? TourHost { get; init; }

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
		_machine = new OpenTP.RseMachine( RseData, _runtimeHost, TourHost );

		GD.Print(
			$"[GodotRideVM] '{Name}' ready: {_machine.Program.Instructions.Count} instructions, " +
			$"{Math.Max( 1, RseData.VariableCount )} vars, strings=[{string.Join( ",", RseData.Strings )}]" );
	}

	public override void _Process( double delta )
	{
		_machine?.Advance( delta, MaxStepsPerTick );
	}

	/// <summary>Set a variable by index (e.g. to send COMMAND to the script).</summary>
	public void SetVar( int index, int value )
	{
		_machine?.SetVar( index, value );
	}

	public bool HasVar( string name ) => _machine?.HasVar( name ) == true;

	public bool SetVar( string name, int value )
	{
		return _machine?.SetVar( name, value ) == true;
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

	private sealed class GodotRseRuntimeHost : OpenTP.IRseRuntimeHost
	{
		private readonly GodotRideVM _owner;

		public GodotRseRuntimeHost( GodotRideVM owner )
		{
			_owner = owner;
		}

		public bool IsAnimationBusy
		{
			get
			{
				var anim = _owner.HmpAnim;
				return anim != null && (
					anim.CurrentState == HmpAnimator.HmpState.Opening ||
					anim.CurrentState == HmpAnimator.HmpState.Closing );
			}
		}

		// GETANIM: -1 when idle (game checks bit 2 of slot state; 0xc=idle has bit 2 set).
		public int GetAnimationState( int animationId, int channel )
		{
			var anim = _owner.HmpAnim;
			if ( anim == null || anim.CurrentState == HmpAnimator.HmpState.Idle )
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
			_owner.EmitSignal( SignalName.ScriptEvent, eventType, param, value );
		}

		public void FlushAnimation( int animationId, int channel )
		{
			_owner.HmpAnim?.LoopSection( 2 );
		}

		public void LoopAnimation( int animationId, int section, int channel )
		{
			_owner.HmpAnim?.LoopSection( section );
		}

		public void TriggerAnimation( int animationId, int segment, int direction, int channel )
		{
			var anim = _owner.HmpAnim;
			if ( anim == null )
				return;

			if ( segment == 0 )
				anim.TriggerClose();
			else if ( segment == 1 )
				anim.TriggerOpen();
			else if ( segment == 2 )
				anim.TriggerHeld();
		}
	}
}
