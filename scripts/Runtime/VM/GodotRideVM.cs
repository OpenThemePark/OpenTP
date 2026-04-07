using Godot;
using System.Collections.Generic;

// Local copy of the RSE opcode enum (source of truth: source/OpenTWI/VM/Opcode.cs).
// Integer values must stay in sync with the .RSE compiled bytecode.
internal enum RseOpcode
{
	NOP = 0, CRIT_LOCK = 1, CRIT_UNLOCK = 2, COPY = 3, SETLV = 4, SUB = 5, ENDSLICE = 6,
	GETTIME = 7, ADDOBJ = 8, ADDOBJ_EXT = 9, KILLOBJ = 10, FADEOBJ = 11, SETOBJPARAM = 12,
	EVENT = 13, EVENT_EXT = 14, FLUSHANIM = 15, TRIGANIM = 16, WAITANIM = 17, LOOPANIM = 18,
	TRIGWAITANIM = 19, GETANIM = 20, TRIGANIMSPEED = 21, FLUSHANIM_CH = 22, TRIGANIM_CH = 23,
	WAITANIM_CH = 24, LOOPANIM_CH = 25, TRIGWAITANIM_CH = 26, GETANIM_CH = 27, RAND = 28,
	JSR = 29, RETURN = 30, BRANCH = 31, BRANCH_Z = 32, BRANCH_NZ = 33, BRANCH_NV = 34,
	BRANCH_PV = 35, DBGMSG = 36, NAME = 37, TEST = 38, CMP = 39, PUSH = 40, POP = 41,
	HUSH = 42, HOP = 43, WAIT = 44, WAITABS = 45, WAIT4ANIM = 46, ADD = 47, MULT = 48,
	DIV = 49, MOD = 50, TURBO = 51, END = 52, TOUR = 53, BUMP = 54, COAST = 55,
	ADDHEAD = 56, DELHEAD = 57, LIMBO = 58, UNLIMBO = 59, FORCEUNLIMBO = 60, INLIMBO = 61,
	LIMBOSPACE = 62, SPAWNCHILD = 63, SPAWNSOUND = 64, REMOVECHILD = 65,
	SETVARINCHILD = 66, GETVARINCHILD = 67, SETVARINPARENT = 68, GETVARINPARENT = 69,
	BOUNCESETNODE = 70, BOUNCESETBASE = 71, BOUNCE = 72, UNBOUNCE = 73, FORCEUNBOUNCE = 74,
	BOUNCING = 75, WALKON = 76, WALKOFF = 77, WALKGET = 78, WALKST_FLOAT = 79,
	WALKFLOATSTAT = 80, WALKFLOATSTOP = 81, ENABLELIGHT = 82, DISABLELIGHT = 83,
	SETLIGHT = 84, COLOURLIGHT = 85, STARTSCREAM = 86, STOPSCREAM = 87, SINGLESCREAM = 88,
	SCREAMLEVEL = 89, FINDSCRIPTRAND = 90, GETREMOTEVAR = 91, SETREMOTEVAR = 92,
	REPAIREFFECT = 93, GETCUSTPTCLCODE = 94, SETTIMER = 95, GETTIMER = 96,
	YEAR = 97, MONTH = 98, DAY = 99, HOUR = 100, MIN = 101, SEC = 102, SETREVERB = 103,
	DIPMUSIC = 104, SPARK = 105,
}

/// <summary>
/// Minimal RSE bytecode interpreter for Godot — drives obstacle/ride animation state machines.
///
/// Implemented opcodes (all others are no-ops):
///   NOP, END, NAME, ENDSLICE, COPY, SETLV, ADD, SUB
///   CMP, TEST
///   BRANCH, BRANCH_Z, BRANCH_NZ, BRANCH_NV, BRANCH_PV
///   TRIGANIM  — segment 0=close, 1=open, 2=snap-to-held
///   TRIGWAITANIM — trigger + wait combined
///   WAITANIM, WAIT4ANIM — stall while mid-transition
///   LOOPANIM, FLUSHANIM — switch HmpAnimator loop section
///   WAIT, WAITABS — real-time delays (ms)
///   EVENT (stub — no-op)
///
/// ENDSLICE suspends the script for one Godot _Process tick.
/// The VM runs at most one instruction per tick by default; set
/// <see cref="MaxStepsPerTick"/> higher for faster scripts.
///
/// Variables are held in an integer array indexed by <c>VAR_*</c> ordinals.
/// Three standard "ride" variables (indices 0–2) are pre-defined; extra variables
/// from the RSE string table are appended automatically.
/// </summary>
public partial class GodotRideVM : Node
{
	[Signal]
	public delegate void ScriptEventEventHandler( int eventType, int param, int value );

	// ── Configuration ─────────────────────────────────────────────────────────

	/// <summary>Parsed RSE bytecode to run.</summary>
	internal OpenTPW.RseFile? RseData { get; init; }

	/// <summary>HmpAnimator to drive when TRIGANIM / FLUSHANIM fire.</summary>
	internal HmpAnimator? HmpAnim { get; init; }

	/// <summary>Maximum number of instructions to execute per _Process call.</summary>
	[Export]
	public int MaxStepsPerTick { get; set; } = 64;

	// ── Runtime state ─────────────────────────────────────────────────────────

	private int[] _vars = System.Array.Empty<int>();
	private int   _ip;                       // instruction pointer (word index)
	private bool  _sliceDone;                // set by ENDSLICE, cleared each tick
	private double _waitRemainingMs;         // WAIT / WAITABS remaining
	private bool  _waitForAnim;             // WAITANIM / WAIT4ANIM pending
	private bool  _running;

	// Flag register (CMP / TEST results)
	private bool _flagZero;
	private bool _flagSign;  // negative result

	// Decoded instruction stream: each instruction is a list of words (opcode + operands)
	private readonly List<(int opcode, List<int> operands, int wordOffset)> _instructions = new();
	private readonly Dictionary<string, int> _varIndexByName = new( System.StringComparer.OrdinalIgnoreCase );

	// ── Godot lifecycle ───────────────────────────────────────────────────────

	public override void _Ready()
	{
		if ( RseData == null ) return;

		// Initialise variable array (all zero).
		_vars = new int[System.Math.Max( 1, RseData.VariableCount )];
		BuildVariableIndex();

		// Decode word stream into instruction list.
		DecodeInstructions();

		_ip      = 0;
		_running = true;

		GD.Print( $"[GodotRideVM] '{Name}' ready: {_instructions.Count} instructions, {_vars.Length} vars, strings=[{string.Join(",", RseData.Strings)}]" );
	}

	public override void _Process( double delta )
	{
		if ( !_running || RseData == null || _instructions.Count == 0 ) return;

		// Handle WAIT / WAITABS delay.
		if ( _waitRemainingMs > 0 )
		{
			_waitRemainingMs -= delta * 1000.0;
			if ( _waitRemainingMs > 0 ) return;
			_waitRemainingMs = 0;
		}

		// Handle WAITANIM — stall until HmpAnim returns to Idle.
		if ( _waitForAnim )
		{
			if ( HmpAnim != null && HmpAnim.CurrentState != HmpAnimator.HmpState.Idle ) return;
			_waitForAnim = false;
		}

		// ENDSLICE was hit last tick — reset slice flag and continue.
		_sliceDone = false;

		int steps = 0;
		while ( _running && !_sliceDone && _waitRemainingMs <= 0 && !_waitForAnim && steps < MaxStepsPerTick )
		{
			if ( _ip < 0 || _ip >= _instructions.Count )
			{
				_running = false;
				break;
			}

			ExecuteInstruction( _instructions[_ip++] );
			steps++;
		}
	}

	// ── Instruction decoding ──────────────────────────────────────────────────

	private void DecodeInstructions()
	{
		if ( RseData == null ) return;

		var words = RseData.Words;
		int i = 0;
		while ( i < words.Length )
		{
			uint w = words[i];
			if ( !OpenTPW.RseFile.IsOpcodeWord( w ) ) { i++; continue; }

			int opcode     = OpenTPW.RseFile.WordValue( w );
			int wordOffset = i;
			var operands   = new List<int>();
			i++;

			// Collect following operand words (non-opcode).
			while ( i < words.Length && !OpenTPW.RseFile.IsOpcodeWord( words[i] ) )
			{
				operands.Add( ResolveWord( words[i] ) );
				i++;
			}

			_instructions.Add( (opcode, operands, wordOffset) );
		}
	}

	private void BuildVariableIndex()
	{
		_varIndexByName.Clear();
		if ( RseData == null )
			return;

		for ( int i = 0; i < RseData.VariableNames.Length; i++ )
		{
			var rawName = RseData.VariableNames[i]?.Trim();
			if ( string.IsNullOrWhiteSpace( rawName ) || _varIndexByName.ContainsKey( rawName ) )
				continue;
			_varIndexByName[rawName] = i;

			var normalized = NormalizeVariableName( rawName );
			if ( !string.Equals( normalized, rawName, System.StringComparison.OrdinalIgnoreCase ) &&
			     !_varIndexByName.ContainsKey( normalized ) )
				_varIndexByName[normalized] = i;
		}
	}

	/// <summary>Resolves a word to an integer value (literal, var index placeholder, or branch addr).</summary>
	private int ResolveWord( uint w )
	{
		if ( OpenTPW.RseFile.IsVariableWord( w ) )
			return -(OpenTPW.RseFile.WordValue( w ) + 1); // negative = variable reference
		int mode = OpenTPW.RseFile.ImmediateMode( w );
		return OpenTPW.RseFile.WordValue( w ); // literal or branch addr (same raw value)
	}

	/// <summary>Resolves an operand at runtime: negative means variable reference.</summary>
	private int GetValue( int operand )
	{
		if ( operand < 0 )
		{
			int idx = -(operand + 1);
			return idx >= 0 && idx < _vars.Length ? _vars[idx] : 0;
		}
		return operand;
	}

	private void SetValue( int operand, int value )
	{
		if ( operand < 0 )
		{
			int idx = -(operand + 1);
			if ( idx >= 0 && idx < _vars.Length )
				_vars[idx] = value;
		}
		// literal destinations are no-ops
	}

	// ── Branch address lookup ─────────────────────────────────────────────────

	/// <summary>
	/// Converts a raw branch-address operand (word offset from code start) to an
	/// instruction-list index.  The existing VM multiplies by 4 to get file bytes;
	/// here we just find the instruction with a matching wordOffset.
	/// </summary>
	private int BranchWordToInstrIndex( int branchAddr )
	{
		// branchAddr is a word offset from the start of the instruction region.
		for ( int i = 0; i < _instructions.Count; i++ )
		{
			if ( _instructions[i].wordOffset == branchAddr )
				return i;
		}
		// Fallback: clamp to valid range.
		return System.Math.Clamp( branchAddr, 0, _instructions.Count - 1 );
	}

	// ── Instruction execution ─────────────────────────────────────────────────

	private void ExecuteInstruction( (int opcode, List<int> operands, int wordOffset) instr )
	{
		var (op, ops, _) = instr;
		switch ( (RseOpcode)op )
		{
			case RseOpcode.NOP:
				break;

			case RseOpcode.END:
				_running = false;
				break;

			case RseOpcode.NAME:
				// Name is encoded as a string-table index; already in RseData.Strings.
				break;

			case RseOpcode.ENDSLICE:
				_sliceDone = true; // suspend; continue next tick
				break;

			case RseOpcode.COPY:
				if ( ops.Count >= 2 ) SetValue( ops[0], GetValue( ops[1] ) );
				break;

			case RseOpcode.SETLV:
				// Stub.
				break;

			case RseOpcode.ADD:
				if ( ops.Count >= 2 ) SetValue( ops[0], GetValue( ops[0] ) + GetValue( ops[1] ) );
				break;

			case RseOpcode.SUB:
				if ( ops.Count >= 2 ) SetValue( ops[0], GetValue( ops[0] ) - GetValue( ops[1] ) );
				break;

			case RseOpcode.CMP:
			{
				int a = ops.Count >= 1 ? GetValue( ops[0] ) : 0;
				int b = ops.Count >= 2 ? GetValue( ops[1] ) : 0;
				int r = a - b;
				_flagZero = r == 0;
				_flagSign = r < 0;
				break;
			}

			case RseOpcode.TEST:
			{
				int v = ops.Count >= 1 ? GetValue( ops[0] ) : 0;
				_flagZero = v == 0;
				_flagSign = v < 0;
				break;
			}

			case RseOpcode.BRANCH:
				if ( ops.Count >= 1 ) _ip = BranchWordToInstrIndex( ops[0] );
				break;

			case RseOpcode.BRANCH_Z:
				if ( _flagZero && ops.Count >= 1 ) _ip = BranchWordToInstrIndex( ops[0] );
				break;

			case RseOpcode.BRANCH_NZ:
				if ( !_flagZero && ops.Count >= 1 ) _ip = BranchWordToInstrIndex( ops[0] );
				break;

			case RseOpcode.BRANCH_NV:
				if ( _flagSign && ops.Count >= 1 ) _ip = BranchWordToInstrIndex( ops[0] );
				break;

			case RseOpcode.BRANCH_PV:
				if ( !_flagSign && ops.Count >= 1 ) _ip = BranchWordToInstrIndex( ops[0] );
				break;

			case RseOpcode.TRIGANIM:
			{
				// TRIGANIM channel segment direction
				// Observed in RSE disassemblies:
				//   segment 0 = play transition (CLOSE — reverse/reset to idle)
				//   segment 1 = play transition (OPEN — forward to held)
				//   segment 2 = hold open (go directly to held, no transition)
				int segment   = ops.Count >= 2 ? GetValue( ops[1] ) : 0;
				int direction = ops.Count >= 3 ? GetValue( ops[2] ) : 0;
				if ( HmpAnim != null )
				{
					if      ( segment == 0 ) HmpAnim.TriggerClose();
					else if ( segment == 1 ) HmpAnim.TriggerOpen();
					else if ( segment == 2 ) HmpAnim.TriggerHeld();
				}
				break;
			}

			case RseOpcode.FLUSHANIM:
			case RseOpcode.FLUSHANIM_CH:
				// Stop any playing animation; reset to idle rest.
				HmpAnim?.LoopSection( 2 );
				break;

			case RseOpcode.WAITANIM:
			case RseOpcode.WAITANIM_CH:
			case RseOpcode.WAIT4ANIM:
				// Suspend until HmpAnim is no longer mid-transition.
				if ( HmpAnim != null && ( HmpAnim.CurrentState == HmpAnimator.HmpState.Opening
									   || HmpAnim.CurrentState == HmpAnimator.HmpState.Closing ) )
					_waitForAnim = true;
				break;

			case RseOpcode.LOOPANIM:
			case RseOpcode.LOOPANIM_CH:
			{
				// LOOPANIM channel section — switch loop section (2 = idle/closed, 3 = held/open)
				int section = ops.Count >= 2 ? GetValue( ops[1] ) : 2;
				HmpAnim?.LoopSection( section );
				break;
			}

			case RseOpcode.TRIGWAITANIM:
			case RseOpcode.TRIGWAITANIM_CH:
			{
				// TRIGWAITANIM channel segment direction — trigger + wait combined
				int segment   = ops.Count >= 2 ? GetValue( ops[1] ) : 0;
				if ( HmpAnim != null )
				{
					if      ( segment == 0 ) HmpAnim.TriggerClose();
					else if ( segment == 1 ) HmpAnim.TriggerOpen();
					else if ( segment == 2 ) HmpAnim.TriggerHeld();
					if ( HmpAnim.CurrentState == HmpAnimator.HmpState.Opening
					  || HmpAnim.CurrentState == HmpAnimator.HmpState.Closing )
						_waitForAnim = true;
				}
				break;
			}

			case RseOpcode.TRIGANIM_CH:
				// Same as TRIGANIM but with a channel identifier operand.
				goto case RseOpcode.TRIGANIM;

			case RseOpcode.WAIT:
			{
				// WAIT milliseconds
				int ms = ops.Count >= 1 ? GetValue( ops[0] ) : 0;
				if ( ms > 0 ) _waitRemainingMs = ms;
				break;
			}

			case RseOpcode.WAITABS:
			{
				// WAITABS absolute-time-ms
				int ms = ops.Count >= 1 ? GetValue( ops[0] ) : 0;
				if ( ms > 0 ) _waitRemainingMs = ms;
				break;
			}

			case RseOpcode.EVENT:
			case RseOpcode.EVENT_EXT:
			{
				int eventType = ops.Count >= 1 ? GetValue( ops[0] ) : 0;
				int param = ops.Count >= 2 ? GetValue( ops[1] ) : 0;
				int value = ops.Count >= 3 ? GetValue( ops[2] ) : 0;
				EmitSignal( SignalName.ScriptEvent, eventType, param, value );
				break;
			}

			case RseOpcode.DIPMUSIC:
			case RseOpcode.ADDOBJ:
			case RseOpcode.KILLOBJ:
			case RseOpcode.SETOBJPARAM:
			case RseOpcode.SPAWNSOUND:
			case RseOpcode.STARTSCREAM:
			case RseOpcode.STOPSCREAM:
			case RseOpcode.SCREAMLEVEL:
			case RseOpcode.SPARK:
				// Media / sound stubs — silently ignore.
				break;

			default:
				// Unknown opcode — skip.
				break;
		}
	}

	// ── External control ──────────────────────────────────────────────────────

	/// <summary>Set a variable by index (e.g. to send COMMAND to the script).</summary>
	public void SetVar( int index, int value )
	{
		if ( index >= 0 && index < _vars.Length ) _vars[index] = value;
	}

	public bool HasVar( string name ) => TryGetVarIndex( name, out _ );

	public bool SetVar( string name, int value )
	{
		if ( !TryGetVarIndex( name, out var index ) )
			return false;

		SetVar( index, value );
		return true;
	}

	/// <summary>Read a variable by index.</summary>
	public int GetVar( int index )
		=> index >= 0 && index < _vars.Length ? _vars[index] : 0;

	public int GetVar( string name, int defaultValue = 0 )
	{
		return TryGetVarIndex( name, out var index ) ? GetVar( index ) : defaultValue;
	}

	/// <summary>Variable names from the RSE string table.</summary>
	public string[] VariableNames => RseData?.VariableNames ?? System.Array.Empty<string>();

	private bool TryGetVarIndex( string name, out int index )
	{
		index = -1;
		if ( string.IsNullOrWhiteSpace( name ) )
			return false;

		if ( _varIndexByName.TryGetValue( name.Trim(), out index ) )
			return true;

		var normalized = NormalizeVariableName( name );
		return _varIndexByName.TryGetValue( normalized, out index );
	}

	private static string NormalizeVariableName( string name )
	{
		return name.Trim().Replace( " ", "" ).Replace( "-", "_" );
	}
}
