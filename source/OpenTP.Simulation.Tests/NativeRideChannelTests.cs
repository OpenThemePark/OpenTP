using System;
using System.Text.Json;
using OpenTP.Simulation.Animation;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class NativeRideChannelTests
{
	// Inc dbdrop.RSE PC 135, dbdropm1.MD2 [0,520]. PC53 nearest, with the
	// original 0057fee0 setter, 006a6cf0 scheduler and 004df610 channel request.
	[Theory]
	[InlineData( 60, 15484, 15756, 17301 )]
	[InlineData( 80, 13102, 13332, 14640 )]
	[InlineData( 100, 11355, 11554, 12688 )]
	public void NativeWaitDeadlineIncludesTheRemainingPartOfTheActiveClip(
		int speed, int first, int repeat, int afterIdle )
	{
		const uint now = 10000;
		var move = NativeRideChannel.Start( 5, 520, false, speed, now );
		Assert.Equal( now + (uint)first, move.Deadline );
		Assert.True( move.Waiting( move.Deadline - 1 ) );
		Assert.False( move.Waiting( move.Deadline ) );
		Assert.False( move.Advance( move.Deadline ).Completed );

		// 9 * 33.333332f truncates to 299 at PC53. Rounding to 300 would
		// give an extra millisecond at each of these three settings.
		var running = move with { Progress = 511 };
		var queued = running.Request( 5, 520, false, speed, move.Deadline );
		Assert.Equal( move.Deadline + (uint)repeat, queued.Deadline );
		Assert.Equal( 5, queued.PendingAnimationId );
		Assert.Equal( 511f, queued.Progress );

		var idle = NativeRideChannel.Start( 2, 160, true, speed, 0 ) with { Progress = 100 };
		var boarding = idle.Request( 5, 520, false, speed, now );
		Assert.Equal( now + (uint)afterIdle, boarding.Deadline );
		Assert.Equal( 2, boarding.AnimationId );
		Assert.True( boarding.Loop );
		Assert.Equal( 5, boarding.PendingAnimationId );
	}

	[Fact]
	public void SpeedBroadcastDoesNotRetimeAnActiveMovementOrItsWait()
	{
		var move = NativeRideChannel.Start( 5, 520, false, 80, 10000 );
		var changed = move.SetSpeed( 90 ).Advance( 12000 );
		Assert.Equal( 1.3f, changed.Factor );
		Assert.Equal( 1.4000000953674316f, changed.PendingFactor );
		Assert.Equal( move.Deadline, changed.Deadline );
		Assert.Equal( move.Advance( 12000 ).Progress, changed.Progress );
		// The separate scheduler expression can differ by one binary32 step.
		Assert.Equal( 1.3000000715255737f, move.SetSpeed( 80 ).PendingFactor );
	}

	[Fact]
	public void QueuedClipOverridesLoopAtTransitionAndUsesWholeMillisecondCarry()
	{
		var idle = NativeRideChannel.Start( 2, 160, true, 50, 0 ).Advance( 5000 );
		Assert.Same( idle, idle.Request( 2, 160, true, 80, 5000 ) );
		var queued = idle.Request( 5, 520, false, 60, 5000 ).SetSpeed( 80 );
		var next = queued.Advance( 5500 );
		Assert.Equal( 5, next.AnimationId );
		Assert.Equal( 12, next.PendingAnimationId );
		Assert.Equal( 0f, next.PendingFactor );
		Assert.False( next.Loop );
		Assert.Equal( queued.PendingFactor, next.Factor );
		Assert.Equal( 5372u, next.StartedAt );
		Assert.Equal( 4.992000102996826f, next.Progress );
		Assert.Equal( queued.Deadline, next.Deadline );
	}

	[Fact]
	public void OnlyOneLoopTransitionPerUpdateAndOnlyPastTheEnd()
	{
		// A short synthetic span places the sample exactly on the last tick.
		var loop = NativeRideChannel.Start( 2, 30, true, 50, 0 ).SetSpeed( 100 );
		Assert.False( loop.Waiting( 0 ) );
		var atEnd = loop.Advance( 1000 );
		Assert.Equal( 30f, atEnd.Progress );
		Assert.Equal( 1f, atEnd.Factor );
		Assert.Equal( 1.5f, atEnd.Advance( 1001 ).Factor );
		// Excess elapsed time is capped at one new span, with no modulo operation.
		var late = atEnd.Advance( 10000 );
		Assert.Equal( 9334u, late.StartedAt );
		Assert.Equal( loop.PendingFactor, late.PendingFactor );
	}

	[Fact]
	public void BreakdownAndRepairKeepTheirOwnDeadlinesAndHoldTheFinalPose()
	{
		var broken = NativeRideChannel.Start( 9, 100, false, 80, 0 );
		Assert.Equal( 2333u, broken.Deadline );
		var held = broken.Advance( 3000 );
		Assert.True( held.Completed );
		Assert.Equal( 100f, held.Progress );
		var repair = held.Request( 10, 125, false, 80, 3100 );
		Assert.False( repair.Completed );
		Assert.Equal( 10, repair.AnimationId );
		Assert.Equal( 0f, repair.Progress );
		Assert.Equal( 6073u, repair.Deadline );
		Assert.True( repair.Advance( 6500 ).Completed );
	}

	[Fact]
	public void SerializedChannelResumesWithoutReissuingARequest()
	{
		var queued = NativeRideChannel.Start( 2, 160, true, 50, 200 )
			.Advance( 5200 ).Request( 5, 520, false, 80, 5200 ).SetSpeed( 90 );
		var restored = JsonSerializer.Deserialize<NativeRideChannel>( JsonSerializer.Serialize( queued ) );
		Assert.Equal( queued, restored );
		foreach ( uint now in new uint[] { 5350, 5700, 6000, 17300, 18500, 20200 } )
		{
			queued = queued.Advance( now );
			restored = restored!.Advance( now );
			Assert.Equal( queued, restored );
			Assert.Equal( queued.Waiting( now ), restored.Waiting( now ) );
		}
	}

	[Fact]
	public void ClockWrapUsesUnsignedElapsedAndAnAbsoluteDeadline()
	{
		var wrapped = NativeRideChannel.Start( 5, 520, false, 60, uint.MaxValue - 9 );
		Assert.Equal( 15474u, wrapped.Deadline );
		Assert.False( wrapped.Waiting( uint.MaxValue ) );
		Assert.Equal( NativeRideChannel.Start( 5, 520, false, 60, 0 ).Advance( 100 ).Progress,
			wrapped.Advance( 90 ).Progress );
	}

	[Fact]
	public void PublishedTimingMatchesTheRawRequestAndAdvancePrimitives()
	{
		// A single ordinary model channel with two timing-only descriptors.
		const uint model = 0x1000, state = 0x1200, clock = 0x1400;
		var image = new NativeAnimationRequestImage( model, new byte[0x1000] );
		image.Write( model + 4, 0x1000000 ); // no render-owner accounting
		image.Write( model + 12, 1u << 16 );
		image.Write( model + 16, state );
		image.Write( state + 4, 12 );
		image.Write( state + 0x24, 12 );
		foreach ( uint id in new uint[] { 2, 5 } )
		{
			uint slot = model + 0x18 + id * 12, table = 0x1500 + id * 16, descriptor = 0x1600 + id * 128;
			image.Write( slot, 1 );
			image.Write( slot + 4, 1 );
			image.Write( slot + 8, table );
			image.Write( table + 4, descriptor );
			image.Write( descriptor + 8, id == 2 ? 160u : 520u );
		}

		void Attach( uint descriptor, uint resource ) => Assert.Equal( 0x1700u, descriptor );
		void Tick( uint now )
		{
			image.Write( clock, now );
			NativeAnimationAdvanceCore.Advance( image, model, state, clock, clock, clock + 4,
				Attach, ( _, _, _, _, _ ) => throw new InvalidOperationException(),
				( _, _, _ ) => throw new InvalidOperationException() );
		}
		var live = NativeRideChannel.Start( 2, 160, true, 50, 0 );
		uint Bits( float value ) => BitConverter.SingleToUInt32Bits( value );
		NativeAnimationRequestCore.Request( image, model, 2, 0, 1, Bits( 1 ), 0, 0, 0, Attach );
		Tick( 5000 );
		live = live.Advance( 5000 ).Request( 5, 520, false, 80, 5000 );
		uint nominal = NativeAnimationRequestCore.Request( image, model, 5, 0, 0, Bits( 1.3f ), 0, 5000, 5000, Attach );
		Assert.Equal( 5000u + (uint)((nominal - 300u) / (double)1.3f), live.Deadline );
		foreach ( uint now in new uint[] { 5001, 5333, 5500, 6000, 18000, 19000 } )
		{
			Tick( now );
			live = live.Advance( now );
			Assert.Equal( image.Read( state + 4 ), (uint)live.AnimationId );
			Assert.Equal( image.Read( state + 0xc ), Bits( live.Factor ) );
			Assert.Equal( image.Read( state + 0x10 ), live.StartedAt );
			Assert.Equal( image.Read( state + 0x20 ), Bits( live.Progress ) );
			Assert.Equal( image.Read( state + 0x24 ), (uint)live.PendingAnimationId );
			Assert.Equal( image.Read( state + 0x30 ), Bits( live.PendingFactor ) );
			Assert.Equal( (image.Read( state ) & 4) != 0, live.Completed );
		}
	}
}
