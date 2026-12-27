using Godot;
using OpenTP.Simulation.Animation;
using System;
using System.IO;
using System.Linq;

public partial class GodotRideVM
{
	// 005db892 initial setting and 005df9b0 -> 006b0c00 (+c0). Only Water
	// 2103 has an admitted single-channel script here. No TURBO or TRIGANIM.
	private int? _rideSpeed;
	internal void SetRideSpeed( int speed ) => _rideSpeed = speed;

	// BUMP uses the same native context word but not the Diving Bell animation channel.
	private int? _pendingCircuitSpeed;
	internal void QueueCircuitSpeed( int speed ) => _pendingCircuitSpeed = speed;

	private sealed partial class GodotRseRuntimeHost
	{
		private NativeRideChannel? _rideChannel;
		private Action<NativeRideChannel>? _sampleRide;
		private uint RideTime => unchecked((uint)((LevelLoader)_owner.AnimationHost!).Calendar.CurrentMilliseconds);

		private bool TryRideRequest( int id, int section, int channel, bool loop )
		{
			if ( _owner._rideSpeed is not int speed || _owner.AnimationHost is not LevelLoader loader
				|| channel != -1 || section != 0 || id is not (2 or 5 or 9 or 10) )
				return false;
			if ( _rideChannel != null && loop && _rideChannel.LastLoopId == id ) return true;
			if ( _owner.FindBoundClip( id, section ) is not {} node ||
				!loader.AnimationService.CanControlAnimation( node ) ) return false;
			int ticks = node.GetMeta( "section_ticks", 0 ).AsInt32();
			if ( ticks <= 0 ) return false;
			_requested = true;
			_queuedLoop = null;
			var next = _rideChannel == null
				? NativeRideChannel.Start( id, ticks, loop, speed, RideTime )
				: _rideChannel.Request( id, ticks, loop, speed, RideTime );
			SampleRide( next );
			return true;
		}

		// 004dfa30 uses the game clock. The VM's frame dispatcher remains
		// separate from native scheduler serial assignment (006a6cf0).
		public void UpdateRideChannel()
		{
			if ( _rideChannel is { Completed: false } channel )
				SampleRide( channel.Advance( RideTime ) );
		}

		public void PublishRideSpeed()
		{
			if ( _rideChannel != null && _owner._rideSpeed is int speed )
				_rideChannel = _rideChannel.SetSpeed( speed );

			// 006a6e44..006a6e78 publishes +c0 after this script's slice. Neither
			// circuit uses TURBO. The native modulo-eight context serial is not
			// available here, so use the next port VM slice without inventing a phase.
			if ( _owner._pendingCircuitSpeed is int pending && _owner.AnimationHost is LevelLoader loader &&
				_owner.GetParent() is Node3D root )
			{
				loader.PublishCircuitSpeed( root, pending );
				_owner._pendingCircuitSpeed = null;
			}
		}

		private void SampleRide( NativeRideChannel next )
		{
			if ( _sampleRide == null || _rideChannel?.AnimationId != next.AnimationId )
			{
				var loader = (LevelLoader)_owner.AnimationHost!;
				var node = _owner.FindBoundClip( next.AnimationId, 0 ) ?? throw new InvalidDataException( "Missing ride movement." );
				StopReplacedCompactAnimation( node, node.GetMeta( "dbg_anim_file" ).AsString(), 0 );
				loader.PrepareMovement( node, _owner._previousMovement );
				Occupy( 0, node );
				_owner._previousMovement = node;
				_sampleRide = loader.RideSampler( node );
			}
			_looping = next.Loop;
			_rideChannel = next;
			_sampleRide( next );
		}

		private void RestoreRideChannel( NativeRideChannel? saved )
		{
			_rideChannel = null;
			_sampleRide = null;
			// Old saves finish the current movement on their original clock.
			if ( saved == null ) return;
			// Earlier versions treated Halloween’s Demon (2103) as the Inc Diving Bell.
			// Its ordinary clip was already restored. Ignore only the spurious clock.
			if ( _owner.AnimationHost is LevelLoader { IsWorldPark: true } &&
				_owner.CompactAnimationResourcePath.Equals( "levels/hallow/rides/demon", StringComparison.OrdinalIgnoreCase ) ) return;
			bool Matches( int id, int ticks ) => id is 2 or 5 or 9 or 10 && ticks > 0
				&& _owner.FindBoundClip( id, 0 )?.GetMeta( "section_ticks", 0 ).AsInt32() == ticks;
			if ( !_owner._rideSpeed.HasValue || !Matches( saved.AnimationId, saved.DurationTicks )
				|| saved.PendingAnimationId != 12 && !Matches( saved.PendingAnimationId, saved.PendingDurationTicks )
				|| !float.IsFinite( saved.Progress ) || saved.Progress < 0 || saved.Progress > saved.DurationTicks
				|| !float.IsFinite( saved.Factor ) || saved.Factor <= 0 || !float.IsFinite( saved.PendingFactor )
				|| saved.PendingFactor < 0 || saved.PendingAnimationId != 12 && saved.PendingFactor == 0
				|| Clip( 0 ) != _owner.FindBoundClip( saved.AnimationId, 0 ) )
				throw new InvalidDataException( "Invalid ride channel." );
			SampleRide( saved );
		}
	}
}

public partial class LevelLoader
{
	// Use a single pose clock. The model's section span is independent of
	// the last mesh key, which can occur before the movement itself ends.
	internal Action<NativeRideChannel> RideSampler( Node node )
	{
		var anim = _compactTerrainAnimations.First( state => state.MetadataNode == node );
		anim.RideClock = true;
		anim.LastSeekFraction = -1;
		return channel =>
		{
			anim.IsPlaying = !channel.Completed;
			anim.HasCompleted = channel.Completed;
			anim.ShouldLoop = channel.Loop;
			anim.ElapsedMs = channel.Progress * (double)AnimationTickMs;
			float duration = anim.TransformPlayback == null ? channel.DurationTicks : anim.TransformDurationTicks;
			SeekAnimationInternal( anim, Math.Min( 1, channel.Progress / Math.Max( 1, duration ) ) );
		};
	}
}
