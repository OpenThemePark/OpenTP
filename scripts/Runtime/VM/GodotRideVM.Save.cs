using Godot;
using System;
using System.Linq;
using System.IO;

// The VM's wait conditions use the actual compact clip, including its loop flag.
// These channel numbers are local to the same RSE, never Godot instance IDs.
public partial class GodotRideVM
{
	internal sealed record ClipState( int Channel, int Index, double Elapsed, bool Playing, bool Completed, bool Loop );
	internal sealed record PendingLoop( int Id, int Section, int Channel );
	internal sealed record Playback( bool Requested, bool Looping, int Duration, PendingLoop? Pending, ClipState[] Clips )
	{
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public OpenTP.Simulation.Animation.NativeRideChannel? RideChannel { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public uint? CarpetIdleDeadline { get; init; }
	}
	internal sealed record Checkpoint( OpenTP.RseMachine.Snapshot Machine, Playback Host )
	{
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public OpenTP.Simulation.FlyingRides.ScienceTourFlight.Snapshot? Tour { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public OpenTP.Simulation.FlyingRides.WorldTourFlight.Snapshot? WorldTour { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public ClipState[]? BirdClips { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public OpenTP.RseMachine.Snapshot? Companion { get; init; }
	}

	internal Checkpoint? CaptureScript() => _machine != null && _runtimeHost != null
		? new( _machine.Capture(), _runtimeHost.Capture() ) { Tour = _scienceTour?.Flight.Capture(), WorldTour = _worldTour?.Capture(),
			BirdClips = _captureBirds?.Invoke(), Companion = _machine.ActiveCompanion?.Capture() } : null;

	internal void RestoreScript( Checkpoint state )
	{
		if ( _machine == null || _runtimeHost == null ) throw new InvalidDataException( "Missing RSE." );
		if ( (state.WorldTour == null) != (_worldTour == null) )
			throw new InvalidDataException( "Missing or unexpected Jurassic Tours flight." );
		if ( (state.Tour == null) != (_scienceTour == null) )
			throw new InvalidDataException( "Missing or unexpected High Flyer flight." );
		if ( state.Tour != null ) _scienceTour!.Flight.Validate( state.Tour );
		_machine.Restore( state.Machine );
		_machine.RestoreCompanion( state.Companion );
		_runtimeHost.Restore( state.Host );
		if ( state.WorldTour != null )
		{
			_worldTour!.Restore( state.WorldTour, _rebindBird! );
			if ( state.BirdClips != null ) _restoreBirds!( state.BirdClips );
			_drawBirds!( true );
		}
		if ( state.Tour != null )
		{
			_scienceTour!.Flight.Restore( state.Tour, _rebindPlane! );
			if ( AnimationHost is LevelLoader park ) park.DrawScienceFlight( true );
		}
	}

	private sealed partial class GodotRseRuntimeHost
	{
		public Playback Capture()
		{
			var clips = new System.Collections.Generic.List<ClipState>();
			if ( _owner.AnimationHost is LevelLoader loader )
				foreach ( var (channel, node) in _channels )
				{
					int index = _owner.CompactAnimationNodes.ToList().IndexOf( node );
					if ( index >= 0 && loader.CaptureClip( node, channel, index ) is { } clip ) clips.Add( clip );
				}
			return new( _requested, _looping, RequestedAnimationMilliseconds,
				_queuedLoop is { } q ? new( q.Id, q.Section, q.Channel ) : null, [.. clips] )
				{ RideChannel = _rideChannel, CarpetIdleDeadline = _carpetIdleDeadline };
		}

		public void Restore( Playback p )
		{
			if ( p.CarpetIdleDeadline != null && ( p.Looping || p.Pending != null || p.RideChannel != null ||
				_owner._machine?.IsWaitingForAnimation != true || !IsCarpetIdleWait() ) )
				throw new InvalidDataException( "Invalid Magic Carpet idle wait." );
			_carpetIdleDeadline = p.CarpetIdleDeadline;
			_requested = p.Requested;
			_looping = p.Looping;
			RequestedAnimationMilliseconds = p.Duration;
			_queuedLoop = p.Pending is { } q ? (q.Id, q.Section, q.Channel) : null;
			if ( _owner.AnimationHost is not LevelLoader loader ) return;
			foreach ( var old in _channels.Values ) _owner.AnimationHost.AnimationService.StopAnimation( old );
			_channels.Clear();
			foreach ( var clip in p.Clips )
			{
				if ( (uint)clip.Index >= _owner.CompactAnimationNodes.Count )
					throw new InvalidDataException( "Missing animation channel." );
				var node = _owner.CompactAnimationNodes[clip.Index];
				loader.RestoreClip( node, clip );
				Occupy( clip.Channel, node );
			}
			RestoreRideChannel( p.RideChannel );
		}
	}
}

public partial class LevelLoader
{
	internal GodotRideVM.ClipState? CaptureClip( Node node, int channel, int index )
	{
		var anim = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == node );
		return anim == null ? null : new( channel, index, anim.ElapsedMs, anim.IsPlaying, anim.HasCompleted, anim.ShouldLoop );
	}

	internal void RestoreClip( Node node, GodotRideVM.ClipState clip )
	{
		var anim = _compactTerrainAnimations.FirstOrDefault( a => a.MetadataNode == node )
			?? throw new InvalidDataException( "Missing compact animation." );
		anim.ElapsedMs = clip.Elapsed;
		anim.ShouldLoop = clip.Loop;
		anim.HasCompleted = clip.Completed;
		anim.IsPlaying = clip.Playing;
		anim.LastSeekFraction = -1;
		if ( anim.TransformPlayback != null )
			AdvanceTransformAnimationFrame( anim, true );
		else if ( clip.Completed ) SeekAnimationInternal( anim, 1 );
	}
}
