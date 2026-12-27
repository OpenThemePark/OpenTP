using System.Text.Json;
using static OpenTP.Files.Tests.RseTestData;

namespace OpenTP.Files.Tests;

public sealed class RseMachineSaveTests
{
	private static RseMachine Restart( RseMachine machine, IRseRuntimeHost? host = null )
	{
		string json = JsonSerializer.Serialize( machine.Capture() );
		var copy = new RseMachine( machine.Program.Source, host );
		copy.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( json )! );
		Assert.Equal( json, JsonSerializer.Serialize( copy.Capture() ) );
		return copy;
	}

	[Fact]
	public void LiteralGetTimerReleasesTheRobotBranchAtTheSavedParkDeadline()
	{
		int now = 72000;
		var file = BuildFile( [
			Opcode( RseOpcode.SETTIMER ), Literal( 300 ),
			Opcode( RseOpcode.TEST ), Literal( 1 ),
			Opcode( RseOpcode.GETTIMER ), Literal( 0 ),
			Opcode( RseOpcode.BRANCH_NZ ), Address( 11 ),
			Opcode( RseOpcode.COPY ), Variable( 0 ), Literal( 42 ),
			Opcode( RseOpcode.ENDSLICE ),
			Opcode( RseOpcode.BRANCH ), Address( 2 ),
		] );
		var machine = new RseMachine( file );
		machine.BindParkClock( () => now );
		machine.Advance( 0 );
		Assert.Equal( 72300, machine.Capture().Deadline );
		var copy = new RseMachine( file );
		copy.BindParkClock( () => now );
		copy.Restore( JsonSerializer.Deserialize<RseMachine.Snapshot>( JsonSerializer.Serialize( machine.Capture() ) )! );
		now += 299;
		copy.Advance( 5 ); // five seconds of VM time, only 299 ms in the park
		Assert.Equal( 0, copy.GetVar( 0 ) );
		Assert.Equal( 1, copy.Capture().ConditionResult );
		now++;
		copy.Advance( 0 );
		Assert.Equal( 42, copy.GetVar( 0 ) );
	}

	[Fact]
	public void PassengerSlotsKeepDeadlinesAndReleaseExactlyOnce()
	{
		// 006aa654, 006aa6ea: strictly past the deadline and in the first 200 ms of a bounce.
		var live = new RseMachine( BuildFile( [
			Opcode( RseOpcode.BOUNCESETNODE ), Literal( 8 ),
			Opcode( RseOpcode.BOUNCESETBASE ), Literal( 6 ),
			Opcode( RseOpcode.BOUNCE ), Literal( 7 ), Literal( 2 ),
			Opcode( RseOpcode.WALKON ), Literal( 9 ), Literal( 1 ), Literal( 2 ), Literal( 3 ),
			Literal( 4 ), Literal( 2 ), Literal( 1 ),
			Opcode( RseOpcode.WALKOFF ), Literal( 9 ),
			Opcode( RseOpcode.ENDSLICE ),
			Opcode( RseOpcode.UNBOUNCE ), Variable( 0 ),
			Opcode( RseOpcode.WALKGET ), Variable( 1 ),
			Opcode( RseOpcode.ENDSLICE ),
			Opcode( RseOpcode.BRANCH ), Address( 18 ),
		], variableCount: 2, bounceSize: 8, walkSize: 1 ) );
		live.Advance( 0 );
		live.Advance( 0.05 );
		var copy = Restart( live );
		Assert.True( copy.TryGetBouncer( 7, out int node, out long elapsed ) );
		Assert.Equal( (8, 50L, 6), (node, elapsed, copy.BounceBase) );
		foreach ( var (ms, bounced, walked) in new[] { (50, 0, 9), (1900, 0, 0), (500, 0, 0), (600, 7, 0), (10, 0, 0) } )
		{
			live.Advance( ms / 1000.0 );
			copy.Advance( ms / 1000.0 );
			Assert.Equal( (bounced, walked), (copy.GetVar( 0 ), copy.GetVar( 1 )) );
			Assert.Equal( JsonSerializer.Serialize( live.Capture() ), JsonSerializer.Serialize( copy.Capture() ) );
		}
	}

	[Fact]
	public void NestedCallsKeepFlagsTimersAndBothValueStacksAcrossAWait()
	{
		var live = new RseMachine( BuildFile( [
			Opcode( RseOpcode.PUSH ), Literal( 1 ), Opcode( RseOpcode.PUSH ), Literal( 2 ),
			Opcode( RseOpcode.HUSH ), Literal( 3 ), Opcode( RseOpcode.HUSH ), Literal( 4 ),
			Opcode( RseOpcode.SETTIMER ), Literal( 7 ), Literal( 41 ),
			Opcode( RseOpcode.JSR ), Address( 14 ), Opcode( RseOpcode.END ),
			Opcode( RseOpcode.JSR ), Address( 24 ),
			Opcode( RseOpcode.POP ), Variable( 1 ), Opcode( RseOpcode.HOP ), Variable( 3 ),
			Opcode( RseOpcode.GETTIMER ), Variable( 4 ), Literal( 7 ), Opcode( RseOpcode.RETURN ),
			Opcode( RseOpcode.CMP ), Literal( 3 ), Literal( 4 ),
			Opcode( RseOpcode.WAIT ), Literal( 500 ),
			Opcode( RseOpcode.BRANCH_NV ), Address( 32 ), Opcode( RseOpcode.END ),
			Opcode( RseOpcode.POP ), Variable( 0 ), Opcode( RseOpcode.HOP ), Variable( 2 ),
			Opcode( RseOpcode.RETURN ),
		], variableCount: 5 ) );
		live.Advance( 0 );
		live.Advance( 0.125 );
		var copy = Restart( live );
		Assert.Equal( 375.0, copy.WaitRemainingMilliseconds );
		copy.Advance( 0.375 );
		Assert.False( copy.IsRunning );
		Assert.Equal( new[] { 2, 1, 4, 3, 41 }, copy.Capture().Variables );
	}

	[Fact]
	public void AnimationWaitResumesWithoutRetriggeringTheClip()
	{
		var host = new BusyHost();
		var live = new RseMachine( BuildFile( [ Opcode( RseOpcode.WAIT4ANIM ), Opcode( RseOpcode.END ) ] ), host );
		live.Advance( 0 );
		var copy = Restart( live, host );
		copy.Advance( 0.1 );
		Assert.True( copy.IsWaitingForAnimation );
		host.IsAnimationBusy = false;
		copy.Advance( 0.1 );
		Assert.False( copy.IsRunning );
		Assert.Equal( 1, host.Finishes );
	}

	private sealed class BusyHost : IRseRuntimeHost
	{
		public bool IsAnimationBusy { get; set; } = true;
		public int Finishes { get; private set; }
		public void FinishAnimationLoop() => Finishes++;
		public void EmitEvent( int eventType, int param, int value, bool isExtended ) { }
		public void FlushAnimation( int animationId, int channel ) { }
		public void LoopAnimation( int animationId, int section, int channel ) { }
		public void TriggerAnimation( int animationId, int segment, int direction, int channel ) { }
	}

	[Fact]
	public void InvalidCheckpointOrDifferentBytecodeCannotOverwriteLiveState()
	{
		var live = new RseMachine( BuildFile( [ Opcode( RseOpcode.END ) ] ) );
		live.SetVar( 0, 23 );
		var state = live.Capture();
		state.Variables[0] = 77;
		var other = new RseMachine( BuildFile( [ Opcode( RseOpcode.ENDSLICE ) ] ) );
		Assert.Throws<InvalidDataException>( () => live.Restore( other.Capture() ) );
		Assert.Throws<InvalidDataException>( () => live.Restore( state with { Calls = [ 2 ] } ) );
		Assert.Throws<InvalidDataException>( () => live.Restore( state with { Bouncing = null! } ) );
		Assert.Throws<InvalidDataException>( () => live.Restore( state with { ElapsedMilliseconds = double.NaN } ) );
		Assert.Equal( 23, live.GetVar( 0 ) );
	}
}
