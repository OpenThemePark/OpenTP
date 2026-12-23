namespace OpenTP;

public interface IRseRuntimeHost
{
	bool IsAnimationBusy { get; }

	void FlushAnimation( int animationId, int channel );

	void LoopAnimation( int animationId, int section, int channel );

	void TriggerAnimation( int animationId, int segment, int direction, int channel );

	// WAITANIM requests its selected section before yielding. Hosts can override
	// this when they have a duration-aware request path; legacy hosts start it
	// through the existing trigger adapter with the native default direction.
	void RequestWaitAnimation( int animationId, int section, int channel )
		=> TriggerAnimation( animationId, section, 0, channel );

	void EmitEvent( int eventType, int param, int value, bool isExtended );

	// TRIGANIM (006a7dbf) publishes the requested clip length into its third
	// operand when that operand is a variable. Zero means the host has no length.
	int RequestedAnimationMilliseconds => 0;

	// WAIT4ANIM on a looping clip must end with the current cycle.
	void FinishAnimationLoop() { }

	// GETANIM (20) / GETANIM_CH (27): current animation frame state; -1 = idle.
	int GetAnimationState( int animationId, int channel ) => -1;

	// TURBO (51): bypass every-8-tick stagger while enabled.
	void SetTurboMode( bool enabled ) { }

	// LIMBO family (58–62): timed peep-group queue.
	void LimboGroup( int groupId, int durationMs ) { }
	void UnlimboGroup( int groupId ) { }
	void ForceUnlimboGroup( int groupId ) { }
	bool IsInLimbo( int groupId ) => false;
	int GetLimboSpace() => 0;

	// BUMP: the ride's vehicles (006a9804). Returns the flags result, or null when the host has
	// no vehicles for this ride. Command 2 returns the person getting off.
	int? Bump( int command, int value ) => null;

	// BOUNCE family (70–74): trampoline state for peep groups.
	void BounceSetNode( int nodeIndex ) { }
	void BounceSetBase( int baseValue ) { }
	void BounceGroup( int groupId, int param, int durationMs ) { }
	void UnbounceGroup( int groupId ) { }
	void ForceUnbounceGroup( int groupId ) { }
	bool IsBouncing( int groupId ) => false;

	// WALKON family (76–81): path-waypoint segment control.
	void WalkOnSegment( int p0, int p1, int p2, int p3, int p4, int p5, int p6 ) { }
	void WalkOffSegment( int groupId ) { }
	int GetWalkSegmentState( int segmentId ) => 0;
	/// <summary>The distance between two walk nodes of the model, in model units.</summary>
	float WalkNodeDistance( int fromNode, int fromKind, int toNode, int toKind ) => 0;
	float GetWalkFloat( int segmentId ) => 0f;
	int GetWalkFloatStatus( int segmentId ) => 0;
	void WalkFloatStop( int segmentId ) { }
}
