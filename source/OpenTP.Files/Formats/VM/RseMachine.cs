namespace OpenTP;

public sealed partial class RseMachine
{
	// Optional presentation observer. No object allocation or VM state changes.
	public event Action<RseOpcode, int, int, int, int>? ObjectCue;
	private readonly IRseRuntimeHost? _host;
	private readonly IRseTourRuntimeHost? _tourHost;
	private int _conditionResult;
	private readonly RseNativeClockRandomCore? _nativeServices;
	private readonly RseNativeClockRandomContext? _nativeContext;
	private readonly int[] _variables;
	private readonly Dictionary<string, int> _variableIndexByName = new( StringComparer.OrdinalIgnoreCase );
	private readonly Stack<int> _valueStack = new();
	private readonly Stack<int> _callStack = new();
	private readonly Dictionary<int, int> _timers = new();
	private readonly Stack<int> _hopBuffer = new();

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
		IsRunning = program.Instructions.Count > 0;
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
		if ( _nativeServices is not null && instruction.Opcode == RseOpcode.RAND && ops.Length >= 2 )
		{
			// Snapshot raw words before services can mutate the bytecode or variables.
			uint destination = Program.Source.Words[instruction.WordOffset + 1];
			uint bound = Program.Source.Words[instruction.WordOffset + 2];
			_nativeServices.Rand( _nativeContext!, destination, bound, SetVar );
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
				ApplyArithmetic( ops, static ( left, right ) => right == 0 ? left : left / right );
				break;

			case RseOpcode.MOD:
				ApplyArithmetic( ops, static ( left, right ) => right == 0 ? left : left % right );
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
				if ( !_flagSign && ops.Length >= 1 )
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

			case RseOpcode.SETTIMER:
				if ( ops.Length >= 2 )
					_timers[GetValue( ops[0] )] = GetValue( ops[1] );
				break;

			case RseOpcode.GETTIMER:
				if ( ops.Length >= 2 )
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

			case RseOpcode.ADDOBJ when ops.Length == 4:
				ObjectCue?.Invoke( instruction.Opcode, GetValue( ops[0] ), GetValue( ops[1] ), GetValue( ops[2] ), GetValue( ops[3] ) );
				break;
			case RseOpcode.KILLOBJ or RseOpcode.FADEOBJ when ops.Length == 1:
				ObjectCue?.Invoke( instruction.Opcode, 0, 0, 0, GetValue( ops[0] ) );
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

			// LIMBO family: timed peep-group queuing.
			case RseOpcode.LIMBO:
				_host?.LimboGroup(
					ops.Length >= 1 ? GetValue( ops[0] ) : 0,
					ops.Length >= 2 ? GetValue( ops[1] ) : 0 );
				break;

			case RseOpcode.UNLIMBO:
				_host?.UnlimboGroup( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.FORCEUNLIMBO:
				_host?.ForceUnlimboGroup( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.INLIMBO:
				if ( ops.Length >= 2 )
					SetValue( ops[0], (_host?.IsInLimbo( GetValue( ops[1] ) ) ?? false) ? 1 : 0 );
				break;

			case RseOpcode.LIMBOSPACE:
				if ( ops.Length >= 1 )
					SetValue( ops[0], _host?.GetLimboSpace() ?? 0 );
				break;

			// BOUNCE family: trampoline state for peep groups.
			case RseOpcode.BOUNCESETNODE:
				_host?.BounceSetNode( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.BOUNCESETBASE:
				_host?.BounceSetBase( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.BOUNCE:
				_host?.BounceGroup(
					ops.Length >= 1 ? GetValue( ops[0] ) : 0,
					ops.Length >= 2 ? GetValue( ops[1] ) : 0,
					ops.Length >= 3 ? GetValue( ops[2] ) : 0 );
				break;

			case RseOpcode.UNBOUNCE:
				_host?.UnbounceGroup( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.FORCEUNBOUNCE:
				_host?.ForceUnbounceGroup( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.BOUNCING:
				if ( ops.Length >= 2 )
					SetValue( ops[0], (_host?.IsBouncing( GetValue( ops[1] ) ) ?? false) ? 1 : 0 );
				break;

			// WALKON family: path-waypoint segment control.
			case RseOpcode.WALKON:
				_host?.WalkOnSegment(
					ops.Length >= 1 ? GetValue( ops[0] ) : 0,
					ops.Length >= 2 ? GetValue( ops[1] ) : 0,
					ops.Length >= 3 ? GetValue( ops[2] ) : 0,
					ops.Length >= 4 ? GetValue( ops[3] ) : 0,
					ops.Length >= 5 ? GetValue( ops[4] ) : 0,
					ops.Length >= 6 ? GetValue( ops[5] ) : 0,
					ops.Length >= 7 ? GetValue( ops[6] ) : 0 );
				break;

			case RseOpcode.WALKOFF:
				_host?.WalkOffSegment( ops.Length >= 1 ? GetValue( ops[0] ) : 0 );
				break;

			case RseOpcode.WALKGET:
				if ( ops.Length >= 2 )
					SetValue( ops[0], _host?.GetWalkSegmentState( GetValue( ops[1] ) ) ?? 0 );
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

	private void ApplyArithmetic( RseOperand[] operands, Func<int, int, int> operation )
	{
		if ( operands.Length >= 3 )
		{
			SetValue( operands[0], operation( GetValue( operands[1] ), GetValue( operands[2] ) ) );
			return;
		}

		if ( operands.Length >= 2 )
			SetValue( operands[0], operation( GetValue( operands[0] ), GetValue( operands[1] ) ) );
	}

	private int GetInstructionIndexForBranch( RseOperand operand )
	{
		int branchWordOffset = operand.Kind == RseOperandKind.Address ? operand.Value : GetValue( operand );
		return Program.GetInstructionIndexForWordOffset( branchWordOffset );
	}

	private int GetValue( RseOperand operand )
	{
		if ( operand.Kind == RseOperandKind.Variable )
			return GetVar( operand.Value );

		return operand.Value;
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
