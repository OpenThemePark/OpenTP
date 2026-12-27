using System.Linq;
namespace OpenTP;

public sealed partial class RseMachine
{
	// Optional presentation observer. No object allocation or VM state changes.
	public event Action<RseOpcode, int, int, int, int>? ObjectCue;
	public event Action<int, int, int>? SoundParameter;
	private readonly IRseRuntimeHost? _host;
	private readonly IRseTourRuntimeHost? _tourHost;
	private int _conditionResult;
	private readonly RseNativeClockRandomCore? _nativeServices;
	private readonly RseNativeClockRandomContext? _nativeContext;
	private RseNativeClockRandomCore? _parkTimer;
	private RseNativeClockRandomContext? _parkTimerContext;

	private Func<int>? _nextMapDraw;

	/// <summary>Bind the one-operand ride timers to the park clock. Neither
	/// this nor BindParkRandom changes the decoder or scheduler.</summary>
	public void BindParkClock( Func<int> absoluteMilliseconds )
	{
		if ( _nativeServices != null || _parkTimer != null )
			throw new InvalidOperationException( "The script already has a clock." );
		_parkTimer = new RseNativeClockRandomCore( absoluteMilliseconds,
			() => _nextMapDraw!() );
		_parkTimerContext = new RseNativeClockRandomContext( SetFlags );
	}

	/// <summary>Bind live ride RAND to the same map cell as visitors. Its owner
	/// saves that cell once, independently of the number of scripts.</summary>
	public void BindParkRandom( Func<int> nextRandom )
	{
		ArgumentNullException.ThrowIfNull( nextRandom );
		if ( _parkTimer == null || _nextMapDraw != null )
			throw new InvalidOperationException( "Bind a single map generator after the park clock." );
		_nextMapDraw = nextRandom;
	}

	private readonly int[] _variables;
	private readonly Dictionary<string, int> _variableIndexByName = new( StringComparer.OrdinalIgnoreCase );
	private readonly Stack<int> _valueStack = new();
	private readonly Stack<int> _callStack = new();
	private readonly Dictionary<int, int> _timers = new();
	private readonly Stack<int> _hopBuffer = new();
	// 006a9e7d: +24 points to pairs of signed dwords. +58 is capacity, +60 a separate counter.
	private readonly LimboSlot[] _limbo;
	private int _limboCount;
	private RseNativeClockRandomContext? _limboClock;
	// Game.exe:006aa555 and after: one slot a person, as many as the script header asks.
	private (int Person, long Start, long End)[] _bouncing = [];
	// +0x70: the model node of the first slot. 006af013 sets 1.
	private int _bounceNode = 1;

	/// <summary>+0x6e: how high above the attraction people bounce from.</summary>
	public int BounceBase { get; private set; }

	/// <summary>The model node a bouncing person is drawn at and the time they have bounced.</summary>
	public bool TryGetBouncer( int person, out int node, out long milliseconds )
	{
		int slot = Array.FindIndex( _bouncing, entry => entry.Person == person && person != 0 );
		node = _bounceNode + slot;
		milliseconds = slot < 0 ? 0 : (long)ElapsedMilliseconds - _bouncing[slot].Start;
		return slot >= 0;
	}
	// Game.exe:006aa7b7 and after: the way onto the ride and back, one slot a person.
	private record struct Walker( int Person, int OffFrom, int OffTo, int Kind, bool Off, long End );
	private Walker[] _walkers = [];

	public RseMachine( RseFile file, IRseRuntimeHost? host = null, IRseTourRuntimeHost? tourHost = null, RseNativeClockRandomCore? nativeServices = null )
		: this( RseProgram.Decode( file, nativeMode: nativeServices is not null ), host, tourHost, nativeServices )
	{
	}

	public RseMachine( RseProgram program, IRseRuntimeHost? host = null, IRseTourRuntimeHost? tourHost = null, RseNativeClockRandomCore? nativeServices = null )
	{
		Program = program ?? throw new ArgumentNullException( nameof( program ) );
		_nativeServices = nativeServices;
		_nativeContext = nativeServices is null ? null : new RseNativeClockRandomContext( SetFlags ) { Deadline = 0 };
		_host = host;
		_tourHost = tourHost ?? host as IRseTourRuntimeHost;
		_variables = new int[Math.Max( 1, program.Source.VariableCount )];
		BuildVariableIndex();
		_limbo = new LimboSlot[Math.Max( 0, program.Source.LimboSize )];
		_bouncing = new (int, long, long)[Math.Max( 0, program.Source.BounceSize )];
		_walkers = new Walker[Math.Max( 0, program.Source.WalkSize )];
		IsRunning = program.Instructions.Count > 0;
	}

	// A single optional companion sharing the same ride. No script is resolved
	// by the VM itself. The owner admits the archive entry and ticks both VMs.
	private RseMachine? _parent;
	private RseMachine? _companion;
	private int _spawnOffset;
	public RseMachine? ActiveCompanion { get; private set; }

	public void BindCompanion( int offset, RseMachine companion )
	{
		ArgumentNullException.ThrowIfNull( companion );
		if ( ReferenceEquals( this, companion ) || _companion != null || _parent != null ||
			companion._parent != null || companion._companion != null || Program.Source.PoolName( offset ) == null )
			throw new InvalidOperationException( "Invalid RSE companion binding." );
		_spawnOffset = offset;
		_companion = companion;
		companion._parent = this;
	}

	public void RestoreCompanion( Snapshot? saved )
	{
		ActiveCompanion = null;
		if ( saved == null ) return;
		if ( _companion == null ) throw new InvalidDataException( "Missing RSE companion." );
		_companion.Restore( saved );
		ActiveCompanion = _companion;
	}

	public RseProgram Program { get; }

	public double ElapsedMilliseconds { get; private set; }

	public int InstructionPointer { get; private set; }

	public bool IsRunning { get; private set; }

	public bool IsWaitingForAnimation { get; private set; }

	public bool SliceBlocked { get; private set; }

	public double WaitRemainingMilliseconds { get; private set; }

	public IReadOnlyList<string> VariableNames => Program.Source.VariableNames;

	public void Advance( double deltaSeconds, int maxSteps = 64 )
	{
        if ( _nativeInstructionBinding is not null )
            throw new InvalidOperationException( "A native instruction context is bound; Advance is a separate legacy execution mode." );
		if ( !IsRunning || Program.Instructions.Count == 0 )
			return;

		if ( deltaSeconds > 0 )
			ElapsedMilliseconds += deltaSeconds * 1000.0;

		if ( WaitRemainingMilliseconds > 0 )
		{
			WaitRemainingMilliseconds = Math.Max( 0, WaitRemainingMilliseconds - ( deltaSeconds * 1000.0 ) );
			if ( WaitRemainingMilliseconds > 0 )
				return;
		}

		if ( IsWaitingForAnimation )
		{
			if ( _host?.IsAnimationBusy == true )
				return;

			IsWaitingForAnimation = false;
		}

		if ( SliceBlocked )
			SliceBlocked = false;

		int steps = 0;
		int budget = Math.Max( 1, maxSteps );
		while ( IsRunning &&
		        !SliceBlocked &&
		        WaitRemainingMilliseconds <= 0 &&
		        !IsWaitingForAnimation &&
		        steps < budget )
		{
			if ( InstructionPointer < 0 || InstructionPointer >= Program.Instructions.Count )
			{
				IsRunning = false;
				break;
			}

			ExecuteInstruction( Program.Instructions[InstructionPointer++] );
			steps++;
		}
	}

	public int GetVar( int index )
		=> _nativeInstructionBinding is not null ? _nativeInstructionBinding.ReadVariable( index )
            : index >= 0 && index < _variables.Length ? _variables[index] : 0;

	public int GetVar( string name, int defaultValue = 0 )
		=> TryGetVarIndex( name, out int index ) ? GetVar( index ) : defaultValue;

	public bool HasVar( string name )
		=> TryGetVarIndex( name, out _ );

	public void SetVar( int index, int value )
	{
		if ( _nativeInstructionBinding is not null )
		{
			_nativeInstructionBinding.WriteVariable( index, value );
			return;
		}
		if ( index >= 0 && index < _variables.Length )
			_variables[index] = value;
	}

	public bool SetVar( string name, int value )
	{
		if ( !TryGetVarIndex( name, out int index ) )
			return false;

		SetVar( index, value );
		return true;
	}

	public bool TryGetVarIndex( string name, out int index )
	{
		index = -1;
		if ( string.IsNullOrWhiteSpace( name ) )
			return false;

		if ( _variableIndexByName.TryGetValue( name.Trim(), out index ) )
			return true;

		string normalized = NormalizeVariableName( name );
		return _variableIndexByName.TryGetValue( normalized, out index );
	}

	private void BuildVariableIndex()
	{
		_variableIndexByName.Clear();
		for ( int i = 0; i < Program.Source.VariableNames.Length; i++ )
		{
			string? rawName = Program.Source.VariableNames[i]?.Trim();
			if ( string.IsNullOrWhiteSpace( rawName ) || _variableIndexByName.ContainsKey( rawName ) )
				continue;

			_variableIndexByName[rawName] = i;
			string normalized = NormalizeVariableName( rawName );
			if ( !_variableIndexByName.ContainsKey( normalized ) )
				_variableIndexByName[normalized] = i;
		}
	}

	private void ExecuteInstruction( RseInstruction instruction )
	{
		RseOperand[] ops = instruction.Operands;
		if ( instruction.Opcode == RseOpcode.RAND && ops.Length >= 2 && (_nativeServices != null || _nextMapDraw != null) )
		{
			// Snapshot raw words before services can mutate the bytecode or variables.
			uint destination = Program.Source.Words[instruction.WordOffset + 1];
			uint bound = Program.Source.Words[instruction.WordOffset + 2];
			(_nativeServices ?? _parkTimer!).Rand( _nativeContext ?? _parkTimerContext!, destination, bound, SetVar );
			return;
		}
		if ( _nativeServices is not null && instruction.Opcode == RseOpcode.SETTIMER && ops.Length >= 1 )
		{
			uint duration = Program.Source.Words[instruction.WordOffset + 1];
			_nativeServices.SetTimer( _nativeContext!, duration, GetVar );
			return;
		}
		if ( _nativeServices is not null && instruction.Opcode == RseOpcode.GETTIMER && ops.Length >= 1 )
		{
			uint destination = Program.Source.Words[instruction.WordOffset + 1];
			_nativeServices.GetTimer( _nativeContext!, destination, SetVar );
			return;
		}
		if ( _nativeServices is not null && instruction.Opcode == RseOpcode.GETTIME && ops.Length >= 1 )
		{
			uint destination = Program.Source.Words[instruction.WordOffset + 1];
			_nativeServices.GetTime( _nativeContext!, destination, SetVar );
			return;
		}
		switch ( instruction.Opcode )
		{
			case RseOpcode.NOP:
			case RseOpcode.CRIT_LOCK:
			case RseOpcode.CRIT_UNLOCK:
			case RseOpcode.NAME:
				break;

			case RseOpcode.END:
				IsRunning = false;
				break;

			case RseOpcode.ENDSLICE:
				SliceBlocked = true;
				break;

			case RseOpcode.COPY:
				// 006a7452–006a74dd: tagged destination, signed low-word immediate,
				// then reload the destination into the same +48 result register.
				if ( ops.Length >= 2 &&
				     (Program.Source.Words[instruction.WordOffset + 1] & 0xff000000u) == 0x40000000u )
				{
					uint raw = Program.Source.Words[instruction.WordOffset + 2];
					int value = (raw & 0xff000000u) == 0x40000000u ? GetValue( ops[1] ) : unchecked((short)raw);
					SetValue( ops[0], value );
					SetFlags( GetValue( ops[0] ) );
				}
				break;

			case RseOpcode.SETLV:
				if ( ops.Length >= 2 )
					SetValue( ops[0], GetValue( ops[1] ) );
				break;

			case RseOpcode.ADD:
				ApplyArithmetic( ops, static ( left, right ) => left + right );
				break;

			case RseOpcode.SUB:
				ApplyArithmetic( ops, static ( left, right ) => left - right );
				break;

			case RseOpcode.MULT:
				ApplyArithmetic( ops, static ( left, right ) => left * right );
				break;

			case RseOpcode.DIV:
				ApplyArithmetic( ops, static ( left, right ) => right == 0 ? 0 : left / right );
				break;

			case RseOpcode.MOD:
				ApplyArithmetic( ops, static ( left, right ) => right == 0 ? 0 : left % right );
				break;

			case RseOpcode.CMP:
			{
				int left = ops.Length >= 1 ? GetValue( ops[0] ) : 0;
				int right = ops.Length >= 2 ? GetValue( ops[1] ) : 0;
				SetFlags( left - right );
				break;
			}

			case RseOpcode.TEST:
				SetFlags( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.BRANCH:
				if ( ops.Length >= 1 )
					InstructionPointer = GetInstructionIndexForBranch( ops[0] );
				break;

			case RseOpcode.BRANCH_Z:
				if ( _flagZero && ops.Length >= 1 )
					InstructionPointer = GetInstructionIndexForBranch( ops[0] );
				break;

			case RseOpcode.BRANCH_NZ:
				if ( !_flagZero && ops.Length >= 1 )
					InstructionPointer = GetInstructionIndexForBranch( ops[0] );
				break;

			case RseOpcode.BRANCH_NV:
				if ( _flagSign && ops.Length >= 1 )
					InstructionPointer = GetInstructionIndexForBranch( ops[0] );
				break;

			case RseOpcode.BRANCH_PV:
				// 006a8e34..006a8e37: JLE skips the branch at zero as well.
				// dbdrop.RSE word 153 must exit after its last countdown.
				if ( _conditionResult > 0 && ops.Length >= 1 )
					InstructionPointer = GetInstructionIndexForBranch( ops[0] );
				break;

			case RseOpcode.JSR:
				if ( ops.Length >= 1 )
				{
					_callStack.Push( InstructionPointer );
					InstructionPointer = GetInstructionIndexForBranch( ops[0] );
				}
				break;

			case RseOpcode.RETURN:
				InstructionPointer = _callStack.Count > 0 ? _callStack.Pop() : Program.Instructions.Count;
				break;

			case RseOpcode.PUSH:
				if ( ops.Length >= 1 )
					_valueStack.Push( GetValue( ops[0] ) );
				break;

			case RseOpcode.POP:
				if ( ops.Length >= 1 && _valueStack.Count > 0 )
					SetValue( ops[0], _valueStack.Pop() );
				break;

			case RseOpcode.WAIT:
				WaitRemainingMilliseconds = ops.Length >= 1 ? Math.Max( 0, GetValue( ops[0] ) ) : 0;
				break;

			case RseOpcode.WAITABS:
				if ( ops.Length >= 1 )
				{
					int targetTime = GetValue( ops[0] );
					WaitRemainingMilliseconds = Math.Max( 0, targetTime - ElapsedMilliseconds );
				}
				break;

			case RseOpcode.GETTIME:
				if ( ops.Length >= 1 )
					SetValue( ops[0], (int)ElapsedMilliseconds );
				break;

			// 006ab2c8 and 006ab2f7: one deadline per script. Robot.RSE
			// polls GETTIMER 0 at word 297 and branches on +48, even though
			// the literal destination does not name a variable (006a75f8).
			case RseOpcode.SETTIMER:
				if ( ops.Length == 1 && _parkTimer != null )
					_parkTimer.SetTimer( _parkTimerContext!, Program.Source.Words[instruction.WordOffset + 1], GetVar );
				else if ( ops.Length >= 2 )
					_timers[GetValue( ops[0] )] = GetValue( ops[1] );
				break;

			case RseOpcode.GETTIMER:
				if ( ops.Length == 1 && _parkTimer != null )
					_parkTimer.GetTimer( _parkTimerContext!, Program.Source.Words[instruction.WordOffset + 1], SetVar );
				else if ( ops.Length >= 2 )
				{
					int timerIndex = GetValue( ops[1] );
					_timers.TryGetValue( timerIndex, out int timerValue );
					SetValue( ops[0], timerValue );
				}
				break;

			case RseOpcode.RAND:
				if ( ops.Length >= 2 )
				{
					int maxValue = Math.Max( 0, GetValue( ops[1] ) );
					int result = maxValue > 0 ? Random.Shared.Next( maxValue ) : 0;
					SetValue( ops[0], result );
				}
				break;

			case RseOpcode.FLUSHANIM:
			case RseOpcode.FLUSHANIM_CH:
				_host?.FlushAnimation( ops.Length > 0 ? GetValue( ops[0] ) : 0, GetChannel( ops, instruction.Opcode ) );
				break;

			case RseOpcode.TRIGANIM:
			case RseOpcode.TRIGANIM_CH:
			// Only the gates use it (006A832A). The speed, its fourth operand, is not applied.
			case RseOpcode.TRIGANIMSPEED:
				TriggerAnimation( ops, instruction.Opcode, waitForAnimation: false );
				break;

			case RseOpcode.TRIGWAITANIM:
			case RseOpcode.TRIGWAITANIM_CH:
				TriggerAnimation( ops, instruction.Opcode, waitForAnimation: true );
				break;

			case RseOpcode.LOOPANIM:
			case RseOpcode.LOOPANIM_CH:
				if ( ops.Length >= 1 )
				{
					int section = ops.Length > 1 ? GetValue( ops[1] ) : 0;
					_host?.LoopAnimation( GetValue( ops[0] ), section, GetChannel( ops, instruction.Opcode ) );
				}
				break;

			case RseOpcode.WAITANIM:
			case RseOpcode.WAITANIM_CH:
				if ( ops.Length >= ( HasChannelOperand( instruction.Opcode ) ? 3 : 2 ) )
					_host?.RequestWaitAnimation(
						GetValue( ops[0] ),
						GetValue( ops[1] ),
						GetChannel( ops, instruction.Opcode ) );
				if ( _host?.IsAnimationBusy == true )
					IsWaitingForAnimation = true;
				break;

			case RseOpcode.WAIT4ANIM:
				_host?.FinishAnimationLoop();
				if ( _host?.IsAnimationBusy == true )
					IsWaitingForAnimation = true;
				break;

			// Game.exe 006a7ac9..006a7bac forwards slot, parameter and value to sound handles.
			case RseOpcode.SETOBJPARAM when ops.Length == 3:
				SoundParameter?.Invoke( GetValue( ops[0] ), GetValue( ops[1] ), GetValue( ops[2] ) );
				break;
			case RseOpcode.ADDOBJ when ops.Length == 4:
				ObjectCue?.Invoke( instruction.Opcode, GetValue( ops[0] ), GetValue( ops[1] ), GetValue( ops[2] ), GetValue( ops[3] ) );
				break;
			case RseOpcode.KILLOBJ or RseOpcode.FADEOBJ when ops.Length == 1:
				ObjectCue?.Invoke( instruction.Opcode, 0, 0, 0, GetValue( ops[0] ) );
				break;

			case RseOpcode.SPAWNCHILD when ops.Length == 1 && ops[0].Kind == RseOperandKind.String:
				if ( ops[0].Value == _spawnOffset ) ActiveCompanion = _companion;
				break;
			case RseOpcode.SETVARINCHILD when ops.Length == 2 && ActiveCompanion != null:
				ActiveCompanion.SetVar( GetValue( ops[0] ), GetValue( ops[1] ) );
				break;
			case RseOpcode.GETVARINPARENT when ops.Length == 2 && _parent != null:
				SetValue( ops[0], _parent.GetVar( GetValue( ops[1] ) ) );
				break;
			case RseOpcode.GETVARINCHILD when ops.Length == 2 && _companion != null:
				// Old saves can already be waiting here with no child checkpoint.
				// Start its own script and let the next poll observe its response.
				if ( ActiveCompanion == null ) ActiveCompanion = _companion;
				else SetValue( ops[0], ActiveCompanion.GetVar( GetValue( ops[1] ) ) );
				break;

			case RseOpcode.EVENT:
			case RseOpcode.EVENT_EXT:
				_host?.EmitEvent(
					ops.Length >= 1 ? GetValue( ops[0] ) : 0,
					ops.Length >= 2 ? GetValue( ops[1] ) : 0,
					ops.Length >= 3 ? GetValue( ops[2] ) : 0,
					instruction.Opcode == RseOpcode.EVENT_EXT );
				break;

			// HUSH/HOP: LIFO inter-opcode value buffer (HUSH=push, HOP=pop).
			case RseOpcode.HUSH:
				if ( ops.Length >= 1 )
					_hopBuffer.Push( GetValue( ops[0] ) );
				break;

			case RseOpcode.HOP:
				if ( ops.Length >= 1 )
					SetValue( ops[0], _hopBuffer.Count > 0 ? _hopBuffer.Pop() : 0 );
				break;

			// GETANIM [dest] / GETANIM_CH [dest, channel] (006A82B4, 006A8A0D): the state,
			// -1 when idle, is also the condition result that the following branch tests.
			case RseOpcode.GETANIM:
			case RseOpcode.GETANIM_CH:
			{
				int state = _host?.GetAnimationState( 0, GetChannel( ops, instruction.Opcode ) ) ?? -1;
				SetFlags( state );
				if ( ops.Length >= 1 && ops[0].Kind == RseOperandKind.Variable )
					SetValue( ops[0], state );
				break;
			}

			// TURBO: bypass every-8-tick stagger.
			case RseOpcode.TURBO:
				_host?.SetTurboMode( ops.Length == 0 || GetValue( ops[0] ) != 0 );
				break;

			case RseOpcode.LIMBO:
			case RseOpcode.UNLIMBO:
			case RseOpcode.FORCEUNLIMBO:
			case RseOpcode.INLIMBO:
			case RseOpcode.LIMBOSPACE:
				ExecuteLimbo( instruction );
				break;

			// BUMP (006a9804): the first operand picks the call, the second is its argument.
			case RseOpcode.BUMP:
				if ( ops.Length >= 2 )
				{
					int command = GetValue( ops[0] );
					if ( _host?.Bump( command, command == 4 ? 0 : GetValue( ops[1] ) ) is not { } result )
						break;
					// Commands 2 and 11 also write their result into the operand.
					if ( command is 2 or 11 && ops[1].Kind == RseOperandKind.Variable )
						SetValue( ops[1], result );
					if ( command is 1 or 2 or 4 or 5 or 11 or 12 or 13 or 14 or 16 )
						SetFlags( result );
				}
				break;

			// BOUNCE family: trampoline state for peep groups.
			case RseOpcode.BOUNCESETNODE:
				if ( ops.Length >= 1 )
				{
					_bounceNode = GetValue( ops[0] );
					_host?.BounceSetNode( _bounceNode );
				}
				break;

			case RseOpcode.BOUNCESETBASE:
				if ( ops.Length >= 1 )
				{
					BounceBase = GetValue( ops[0] );
					_host?.BounceSetBase( BounceBase );
				}
				break;

			case RseOpcode.BOUNCE:
				if ( ops.Length >= 2 )
				{
					int person = GetValue( ops[0] ), seconds = GetValue( ops[1] );
					SetFlags( Bounce( person, seconds ) ? 1 : 0 );
					_host?.BounceGroup( person, seconds, seconds * 1000 );
				}
				break;

			// Both release one person and write who it was, or zero, into their operand.
			case RseOpcode.UNBOUNCE:
			case RseOpcode.FORCEUNBOUNCE:
				if ( ops.Length >= 1 )
				{
					int left = Unbounce( force: instruction.Opcode == RseOpcode.FORCEUNBOUNCE );
					SetValue( ops[0], left );
					SetFlags( left );
					if ( left != 0 )
						_host?.UnbounceGroup( left );
				}
				break;

			case RseOpcode.BOUNCING:
				if ( ops.Length >= 1 )
				{
					int bouncing = _bouncing.Count( slot => slot.Person != 0 );
					SetValue( ops[0], bouncing );
					SetFlags( bouncing );
				}
				break;

			// WALKON family: path-waypoint segment control.
			case RseOpcode.WALKON:
				if ( ops.Length >= 7 )
				{
					var walk = new int[7];
					for ( int operand = 0; operand < 7; operand++ )
						walk[operand] = GetValue( ops[operand] );
					WalkOn( walk[0], walk[1], walk[2], walk[3], walk[4], walk[5] );
					_host?.WalkOnSegment( walk[0], walk[1], walk[2], walk[3], walk[4], walk[5], walk[6] );
				}
				break;

			case RseOpcode.WALKOFF:
				if ( ops.Length >= 1 )
				{
					int person = GetValue( ops[0] );
					WalkOff( person );
					_host?.WalkOffSegment( person );
				}
				break;

			// Writes who has walked all the way off, or zero.
			case RseOpcode.WALKGET:
				if ( ops.Length >= 1 )
				{
					int back = WalkedOff();
					SetValue( ops[0], back );
					SetFlags( back );
				}
				break;

			case RseOpcode.WALKST_FLOAT:
				if ( ops.Length >= 2 )
					SetValue( ops[0], (int)(_host?.GetWalkFloat( GetValue( ops[1] ) ) ?? 0f) );
				break;

			case RseOpcode.WALKFLOATSTAT:
				if ( ops.Length >= 2 )
					SetValue( ops[0], _host?.GetWalkFloatStatus( GetValue( ops[1] ) ) ?? 0 );
				break;

			case RseOpcode.WALKFLOATSTOP:
				_host?.WalkFloatStop( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.TOUR:
				// Opt-in only: existing hosts retain their prior unsupported-opcode behavior.
				// Preserve raw command tags and defer variable access to the proven handler.
				if ( _tourHost is not null )
					_tourHost.ExecuteTour( new RseTourOperands(
						Program.Source.Words.AsMemory( instruction.WordOffset + 1, ops.Length ),
						index => GetValue( ops[index] ),
						(index, value) => SetValue( ops[index], value ),
						() => _conditionResult, SetFlags ) );
				break;

			default:
				break;
		}
	}

	private bool _flagZero;
	private bool _flagSign;

	private static bool HasChannelOperand( RseOpcode opcode )
	{
		return opcode is RseOpcode.FLUSHANIM_CH
			or RseOpcode.TRIGANIM_CH
			or RseOpcode.WAITANIM_CH
			or RseOpcode.LOOPANIM_CH
			or RseOpcode.TRIGWAITANIM_CH
			or RseOpcode.GETANIM_CH;
	}

	private void TriggerAnimation( RseOperand[] operands, RseOpcode opcode, bool waitForAnimation )
	{
		// Native handlers 006A7DBF and 006A8503: id, section, duration destination[, channel].
		int count = operands.Length - ( HasChannelOperand( opcode ) ? 1 : 0 );
		if ( count < 2 )
			return;

		// A variable third operand is the duration destination, not a playback direction.
		bool publishesDuration = count > 2 && operands[2].Kind == RseOperandKind.Variable;
		int direction = count > 2 && !publishesDuration ? GetValue( operands[2] ) : 0;
		_host?.TriggerAnimation(
			GetValue( operands[0] ),
			GetValue( operands[1] ),
			direction,
			GetChannel( operands, opcode ) );
		if ( publishesDuration && _host?.RequestedAnimationMilliseconds is > 0 and int duration )
			SetValue( operands[2], duration );

		if ( waitForAnimation && _host?.IsAnimationBusy == true )
			IsWaitingForAnimation = true;
	}

	private int GetChannel( RseOperand[] operands, RseOpcode opcode )
	{
		return HasChannelOperand( opcode ) && operands.Length > 0
			? GetValue( operands[^1] )
			: -1;
	}

	// Every arithmetic handler leaves its result for the next branch: ADD 006a90fa, SUB and
	// MULT 006a75ab, DIV and MOD 006a9247 (a division by zero gives zero).
	private void ApplyArithmetic( RseOperand[] operands, Func<int, int, int> operation )
	{
		if ( operands.Length < 2 )
			return;
		var result = operands.Length >= 3
			? operation( GetValue( operands[1] ), GetValue( operands[2] ) )
			: operation( GetValue( operands[0] ), GetValue( operands[1] ) );
		SetValue( operands[0], result );
		SetFlags( result );
	}

	private int GetInstructionIndexForBranch( RseOperand operand )
	{
		int branchWordOffset = operand.Kind == RseOperandKind.Address ? operand.Value : GetValue( operand );
		return Program.GetInstructionIndexForWordOffset( branchWordOffset );
	}

	private void WalkOn( int person, int from, int to, int offFrom, int offTo, int kind )
	{
		int free = Array.FindIndex( _walkers, walker => walker.Person == 0 );
		if ( free >= 0 )
			_walkers[free] = new( person, offFrom, offTo, kind, false,
				(long)ElapsedMilliseconds + WalkMilliseconds( from, 0x800, to, kind == 4 ? 0x80 : 0x800 ) );
	}

	private void WalkOff( int person )
	{
		int slot = Array.FindIndex( _walkers, walker => walker.Person == person && person != 0 );
		if ( slot < 0 )
			return;

		var walker = _walkers[slot];
		_walkers[slot] = walker with
		{
			Off = true,
			End = (long)ElapsedMilliseconds +
				WalkMilliseconds( walker.OffFrom, walker.Kind == 4 ? 0x80 : 0x800, walker.OffTo, 0x800 ),
		};
	}

	private int WalkedOff()
	{
		int slot = Array.FindIndex( _walkers,
			walker => walker.Person != 0 && walker.Off && (long)ElapsedMilliseconds >= walker.End );
		if ( slot < 0 )
			return 0;

		int person = _walkers[slot].Person;
		_walkers[slot] = default;
		return person;
	}

	// 100 ms for each whole model unit between the two nodes, never less than 100.
	private long WalkMilliseconds( int from, int fromKind, int to, int toKind )
		=> Math.Max( 1, (int)(_host?.WalkNodeDistance( from, fromKind, to, toKind ) ?? 0f) ) * 100L;

	// The park supplies the same absolute clock as SETTIMER. Keep its deadline
	// and the condition register untouched while reading the clock (0040519b).
	private int LimboMilliseconds()
	{
		var clock = _parkTimer ?? _nativeServices;
		if ( clock == null ) // Standalone Advance, including catalog previews.
			return unchecked((int)(long)ElapsedMilliseconds);
		_limboClock ??= new();
		clock.GetTime( _limboClock, 0, static ( _, _ ) => { } );
		return _limboClock.Result;
	}

	private void ExecuteLimbo( RseInstruction instruction )
	{
		var opcode = instruction.Opcode;
		if ( instruction.Operands.Length < ( opcode == RseOpcode.LIMBO ? 2 : 1 ) )
			return;
		// 006a9e21 and 006a9e60 test the entire high byte, otherwise MOVSX the low word.
		static bool Variable( uint word ) => ( word & 0xff000000u ) == 0x40000000u;
		int Scalar( uint word ) => Variable( word ) ? GetVar( RseFile.WordValue( word ) ) : unchecked((short)word);
		uint operand = Program.Source.Words[instruction.WordOffset + 1];
		if ( opcode == RseOpcode.LIMBO )
		{
			int person = Scalar( operand );
			int duration = unchecked(Scalar( Program.Source.Words[instruction.WordOffset + 2] ) * 1000);
			int index = Array.FindIndex( _limbo, static slot => slot.Person == 0 );
			if ( index < 0 )
			{
				SetFlags( 0 );
				return;
			}
			// 006a9eac..d8 writes the person before reading the clock. A full table never reads it.
			_limbo[index] = _limbo[index] with { Person = person };
			int now = LimboMilliseconds();
			_limbo[index] = _limbo[index] with { Deadline = unchecked(now + duration) };
			_limboCount++;
			SetFlags( 1 );
			_host?.LimboGroup( person, duration );
			return;
		}

		// 006a9fe1/006aa006 share 006a8f68. LIMBOSPACE 0 in fotobth.RSE
		// explicitly uses the result register without a destination variable.
		int result;
		if ( opcode == RseOpcode.INLIMBO || opcode == RseOpcode.LIMBOSPACE )
			result = opcode == RseOpcode.INLIMBO ? _limboCount : unchecked(_limbo.Length - _limboCount);
		else
		{
			bool force = opcode == RseOpcode.FORCEUNLIMBO;
			if ( force && !Variable( operand ) ) return; // 006a9f8f preserves +48 and all slots.
			int now = force ? 0 : LimboMilliseconds();
			result = 0;
			for ( int i = 0; i < _limbo.Length; i++ )
			{
				var slot = _limbo[i];
				// Signed JL at 006a9f21, first expired index, not necessarily the oldest arrival.
				if ( slot.Person == 0 || ( !force && slot.Deadline >= now ) ) continue;
				_limboCount--;
				result = slot.Person;
				_limbo[i] = slot with { Person = 0 };
				break;
			}
		}

		SetFlags( result );
		if ( Variable( operand ) ) SetVar( RseFile.WordValue( operand ), result );
		if ( result == 0 ) return;
		if ( opcode == RseOpcode.UNLIMBO ) _host?.UnlimboGroup( result );
		if ( opcode == RseOpcode.FORCEUNLIMBO ) _host?.ForceUnlimboGroup( result );
	}

	private bool Bounce( int person, int seconds )
	{
		int free = Array.FindIndex( _bouncing, slot => slot.Person == 0 );
		if ( free < 0 )
			return false;

		long now = (long)ElapsedMilliseconds;
		_bouncing[free] = (person, now, now + seconds * 1000L);
		return true;
	}

	/// <summary>
	/// Game.exe:006aa654 and 006aa6ea: a person comes off in the first 200 ms of one of their
	/// one second bounces, once their time is over unless forced.
	/// </summary>
	private int Unbounce( bool force )
	{
		long now = (long)ElapsedMilliseconds;
		for ( int i = 0; i < _bouncing.Length; i++ )
		{
			var (person, start, end) = _bouncing[i];
			if ( person == 0 || (!force && end >= now) || (now - start) % 1000 >= 200 )
				continue;

			_bouncing[i] = default;
			return person;
		}

		return 0;
	}

	private int GetValue( RseOperand operand )
	{
		if ( operand.Kind == RseOperandKind.Variable )
			return GetVar( operand.Value );

		// 006ad3a1 sign-extends the low word of a literal: ADD x 65535 takes one away.
		return operand.Kind == RseOperandKind.Literal ? (short)operand.Value : operand.Value;
	}

	private void SetFlags( int value )
	{
		_conditionResult = value;
		_flagZero = value == 0;
		_flagSign = value < 0;
		// Core publication calls back here. Only write a changed cell to avoid
		// recursively republishing, while keeping COPY/TEST/TOUR writers coherent.
		if ( _nativeContext is not null && _nativeContext.Result != value )
			_nativeContext.Result = value;
	}

	private void SetValue( RseOperand operand, int value )
	{
		if ( operand.Kind == RseOperandKind.Variable )
			SetVar( operand.Value, value );
	}

	private static string NormalizeVariableName( string name )
		=> name.Trim().Replace( " ", "" ).Replace( "-", "_" );
}
