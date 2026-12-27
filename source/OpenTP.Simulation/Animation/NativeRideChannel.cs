using System;

namespace OpenTP.Simulation.Animation;

/// <summary>
/// Section zero of the Diving Bell's single movement channel, with PC53 arithmetic.
/// The clock is in absolute game milliseconds. A WAITANIM can release the script
/// while the old movement is still playing. Serialize the entire channel on save.
/// </summary>
public sealed record NativeRideChannel
{
	// 0093b810 and 0093b814, widened from their original binary32 words.
	private static readonly double TickMilliseconds = BitConverter.UInt32BitsToSingle( 0x42055555 );
	private static readonly double TicksPerMillisecond = BitConverter.UInt32BitsToSingle( 0x3cf5c28f );
	private const int Idle = 12;

	public int AnimationId { get; init; } = Idle;
	public int DurationTicks { get; init; }
	public bool Loop { get; init; }
	public bool Completed { get; init; }
	public float Factor { get; init; }
	public uint StartedAt { get; init; }
	public uint UpdatedAt { get; init; }
	public float Progress { get; init; }

	public int PendingAnimationId { get; init; } = Idle;
	public int PendingDurationTicks { get; init; }
	public bool PendingLoop { get; init; }
	public float PendingFactor { get; init; }

	// Script +a0 and +a8. The loop key changes at request time, even if queued.
	public uint Deadline { get; init; }
	public int LastLoopId { get; init; } = 0xffff;

	public static NativeRideChannel Start( int id, int durationTicks, bool loop, int speed, uint now )
		=> new NativeRideChannel().Request( id, durationTicks, loop, speed, now );

	// 006a73b3..006a73d8. The multiply uses the original float constant, then the
	// sum is stored in a single-precision slot before dispatching the instruction.
	private static double SpeedScale( int speed )
		=> unchecked((short)speed) * (double)0.01f + 0.5;

	/// <summary>006a6d9f..006a6ddb, 004e0a70. End of the eligible script slice.
	/// WAITANIM and LOOPANIM both set the multiplier at +e4 to 1000.</summary>
	public NativeRideChannel SetSpeed( int speed )
	{
		float next = (float)(SpeedScale( speed ) * 1000 * (double)0.001f);
		return next == PendingFactor ? this : this with { PendingFactor = next };
	}

	/// <summary>006a7f5d..006a7fa1 polls the absolute unsigned deadline.</summary>
	public bool Waiting( uint now ) => now < Deadline;

	// 006a7fd2..006a8015. Each time contribution is truncated separately.
	private static uint WakeTime( uint now, uint nominal, float factor )
	{
		uint delay = unchecked((uint)(long)(unchecked(nominal - 300u) / (double)factor));
		return unchecked(now + Math.Max( 300u, delay ));
	}

	private static uint Milliseconds( double ticks ) => unchecked((uint)(long)(ticks * TickMilliseconds));

	/// <summary>004df6e9..004df753 queues a missing section behind the current
	/// movement. Its nominal duration is 1000 ms, also the immediate idle
	/// result at 004df791. WAITANIM then uses 006a7fd2..006a8015 as usual.</summary>
	public static uint MissingSectionDeadline( uint now, int speed, int durationTicks, float progress )
	{
		if ( durationTicks < 0 || !float.IsFinite( progress ) || progress < 0 || progress > durationTicks )
			throw new ArgumentOutOfRangeException( nameof( progress ) );
		uint remaining = Milliseconds( (double)durationTicks - progress );
		return WakeTime( now, unchecked(remaining + 1000u), (float)SpeedScale( speed ) );
	}

	/// <summary>Issue one new instruction after any previous wait has released.
	/// 004df610 uses the last published progress, without advancing the model.</summary>
	public NativeRideChannel Request( int id, int durationTicks, bool loop, int speed, uint now )
	{
		if ( id is not (2 or 5 or 9 or 10) ) throw new ArgumentOutOfRangeException( nameof( id ) );
		if ( durationTicks <= 0 ) throw new ArgumentOutOfRangeException( nameof( durationTicks ) );
		if ( loop && LastLoopId == id ) return this; // 006a80bc

		float factor = (float)SpeedScale( speed );
		uint nominal = Milliseconds( durationTicks );
		NativeRideChannel next;
		if ( AnimationId != Idle && !Completed && Progress <= DurationTicks )
		{
			// NativeAnimationRequestCore, 004df6ba..004df747. One pending slot.
			nominal = unchecked(nominal + Milliseconds( (double)DurationTicks - Progress ));
			next = this with
			{
				PendingAnimationId = id, PendingDurationTicks = durationTicks,
				PendingLoop = loop, PendingFactor = factor
			};
		}
		else
		{
			bool carry = AnimationId != Idle && !Completed && Progress > DurationTicks;
			next = Begin( id, durationTicks, loop, factor, carry ? UpdatedAt : now,
				carry ? Progress - DurationTicks : 0 );
		}
		return next with
		{
			LastLoopId = loop ? id : 0xffff,
			Deadline = loop ? 0u : WakeTime( now, nominal == 0 ? 1000u : nominal, factor )
		};
	}

	private static float Position( uint elapsed, float factor )
		=> (float)(elapsed * (double)factor * TicksPerMillisecond);

	// 004df2bb..004df2e2 and 004ded02..004ded34. Carry is bounded by the new
	// span, converted back to whole milliseconds, then sampled at the new speed.
	private NativeRideChannel Begin( int id, int ticks, bool loop, float factor, uint now, float carry )
	{
		uint offset = unchecked((uint)(long)(Math.Min( (double)carry, ticks ) * TickMilliseconds / factor));
		return this with
		{
			AnimationId = id, DurationTicks = ticks, Loop = loop, Completed = false,
			Factor = factor, StartedAt = unchecked(now - offset), UpdatedAt = now,
			Progress = Position( offset, factor )
		};
	}

	/// <summary>One model update, as in NativeAnimationAdvanceCore. At most one
	/// transition is consumed, strictly after passing the last tick.</summary>
	public NativeRideChannel Advance( uint now )
	{
		if ( Completed || AnimationId == Idle ) return this;
		float position = Position( unchecked(now - StartedAt), Factor );
		if ( position <= DurationTicks )
			return this with { Progress = position, UpdatedAt = now };

		float carry = position - DurationTicks;
		if ( PendingAnimationId != Idle )
		{
			// 004dfcd9..004dfd14. A pending movement takes priority over a loop.
			return Begin( PendingAnimationId, PendingDurationTicks, PendingLoop, PendingFactor, now, carry ) with
			{
				PendingAnimationId = Idle, PendingDurationTicks = 0, PendingLoop = false, PendingFactor = 0
			};
		}
		if ( Loop )
			return Begin( AnimationId, DurationTicks, true, PendingFactor == 0 ? Factor : PendingFactor, now, carry );

		// 004dfcb7..004dfcd7 selects hold-end (14). Keep the last pose available.
		return this with { Progress = DurationTicks, Completed = true, StartedAt = now, UpdatedAt = now };
	}
}
