using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace OpenTP;

public sealed partial class RseMachine
{
	// OpenTP checkpoint for Advance(). The animation host owns the clip cursor.
	// Keep the exact seat indices, including holes, and absolute deadlines.
	public readonly record struct LimboSlot( int Person, int Deadline );
	public sealed record LimboState( int Count, LimboSlot[] Slots );
	public readonly record struct BounceSlot( int Person, long Start, long End );
	public readonly record struct WalkSlot( int Person, int OffFrom, int OffTo, int Kind, bool Off, long End );

	public sealed record Snapshot(
		string ProgramId, int InstructionPointer, double ElapsedMilliseconds, double WaitRemainingMilliseconds,
		bool IsRunning, bool IsWaitingForAnimation, bool SliceBlocked, int ConditionResult, bool Zero, bool Sign,
		int[] Variables, int[] Values, int[] Calls, int[] Hops, Dictionary<int, int> Timers,
		int BounceNode, int BounceBase, BounceSlot[] Bouncing, WalkSlot[] Walkers, int Deadline )
	{
		[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
		public LimboState? Limbo { get; init; }
	}

	public Snapshot Capture() => new(
		CheckpointProgramId(), InstructionPointer, ElapsedMilliseconds, WaitRemainingMilliseconds,
		IsRunning, IsWaitingForAnimation, SliceBlocked, _conditionResult, _flagZero, _flagSign,
		[.. _variables], _valueStack.ToArray(), _callStack.ToArray(), _hopBuffer.ToArray(), new( _timers ),
		_bounceNode, BounceBase,
		Array.ConvertAll( _bouncing, b => new BounceSlot( b.Person, b.Start, b.End ) ),
		Array.ConvertAll( _walkers, w => new WalkSlot( w.Person, w.OffFrom, w.OffTo, w.Kind, w.Off, w.End ) ),
		_parkTimerContext?.Deadline ?? 0 )
	{
		Limbo = _limboCount == 0 ? null : new( _limboCount, [.. _limbo] )
	};

	private string CheckpointProgramId()
	{
		if ( _nativeInstructionBinding != null || _nativeServices != null )
			throw new InvalidOperationException( "The native instruction context owns its own execution state." );

		// Matching seat counts alone cannot identify the instruction at a saved PC.
		// Include decoded offsets because alternate decoders can group the same words differently.
		var file = Program.Source;
		using var buffer = new MemoryStream();
		using var writer = new BinaryWriter( buffer );
		writer.Write( file.VariableCount );
		writer.Write( file.StackSize );
		writer.Write( file.LimboSize );
		writer.Write( file.BounceSize );
		writer.Write( file.WalkSize );
		writer.Write( file.Words.Length );
		foreach ( uint word in file.Words ) writer.Write( word );
		writer.Write( file.Strings.Length );
		foreach ( string name in file.Strings ) writer.Write( name );
		foreach ( var op in Program.Instructions ) writer.Write( op.WordOffset );
		return Convert.ToHexString( SHA256.HashData( buffer.GetBuffer().AsSpan( 0, (int)buffer.Length ) ) );
	}

	public void Validate( Snapshot s )
	{
		// RETURN at the outermost level and an instruction yielding at EOF can both leave PC == Count.
		bool OutsideProgram( int pc ) => pc < 0 || pc > Program.Instructions.Count;
		// Even a zero person increments +60 at 006a9ecc, without occupying a slot.
		// Never reconstruct that counter by counting the nonzero IDs.
		if ( s == null || s.ProgramId != CheckpointProgramId() || OutsideProgram( s.InstructionPointer ) ||
			s.Variables?.Length != _variables.Length || s.Bouncing?.Length != _bouncing.Length ||
			s.Walkers?.Length != _walkers.Length || s.Values == null || s.Hops == null || s.Timers == null ||
			s.Calls == null || s.Calls.Any( OutsideProgram ) ||
			( s.Limbo is { } limbo && ( _limbo.Length == 0 || limbo.Slots?.Length != _limbo.Length ||
				limbo.Count < limbo.Slots.Count( slot => slot.Person != 0 ) ) ) ||
			!double.IsFinite( s.ElapsedMilliseconds ) || s.ElapsedMilliseconds < 0 ||
			!double.IsFinite( s.WaitRemainingMilliseconds ) || s.WaitRemainingMilliseconds < 0 )
			throw new InvalidDataException( "Incompatible or incomplete RSE checkpoint." );
	}

	public void Restore( Snapshot s )
	{
		Validate( s );
		if ( _parkTimerContext != null ) _parkTimerContext.Deadline = s.Deadline;
		_limboCount = s.Limbo?.Count ?? 0;
		if ( s.Limbo is { } limbo ) limbo.Slots.CopyTo( _limbo, 0 );
		else Array.Clear( _limbo );
		s.Variables.CopyTo( _variables, 0 );
		RestoreStack( _valueStack, s.Values );
		RestoreStack( _callStack, s.Calls );
		RestoreStack( _hopBuffer, s.Hops );
		_timers.Clear();
		foreach ( var timer in s.Timers ) _timers.Add( timer.Key, timer.Value );

		// 006aa555, 006aa654, 006aa6ea and 006aa7b7. No second BOUNCE or WALKON.
		for ( int i = 0; i < _bouncing.Length; i++ )
		{
			var b = s.Bouncing[i];
			_bouncing[i] = (b.Person, b.Start, b.End);
		}
		for ( int i = 0; i < _walkers.Length; i++ )
		{
			var w = s.Walkers[i];
			_walkers[i] = new( w.Person, w.OffFrom, w.OffTo, w.Kind, w.Off, w.End );
		}
		(_bounceNode, BounceBase) = (s.BounceNode, s.BounceBase);
		(_conditionResult, _flagZero, _flagSign) = (s.ConditionResult, s.Zero, s.Sign);
		InstructionPointer = s.InstructionPointer;
		ElapsedMilliseconds = s.ElapsedMilliseconds;
		WaitRemainingMilliseconds = s.WaitRemainingMilliseconds;
		IsRunning = s.IsRunning;
		IsWaitingForAnimation = s.IsWaitingForAnimation;
		SliceBlocked = s.SliceBlocked;

		static void RestoreStack( Stack<int> target, int[] topFirst )
		{
			target.Clear();
			for ( int i = topFirst.Length - 1; i >= 0; i-- ) target.Push( topFirst[i] );
		}
	}
}
