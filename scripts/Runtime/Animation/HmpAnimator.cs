using Godot;
using System.Collections.Generic;

/// <summary>
/// Legacy experimental adapter for treating an HMP's three byte sections as state
/// tables and seeking associated compact animations. Original HMPs matching the
/// native terrain-cache signature are not animation tables and must not be attached
/// here. The original-game semantics of this state machine remain unproven.
/// </summary>
public partial class HmpAnimator : Node
{
	public enum HmpState { Idle, Opening, Held, Closing }

	// ── Configuration ─────────────────────────────────────────────────────────

	/// <summary>Runtime animation service that owns the compact animation states.</summary>
	internal ILevelAnimationService? AnimationService { get; init; }

	/// <summary>HMP data decoded from the .hmp file.</summary>
	internal OpenTP.HmpFile? HmpData { get; init; }

	/// <summary>
	/// List of (metadataNode, hmpPartIndex) pairs — one per M-file that was bound.
	/// The part index maps to the column in the HMP per-frame table.
	/// </summary>
	internal List<(Node MetadataNode, int PartIndex)> PartBindings { get; init; } = new();

	/// <summary>Duration of one HMP step in milliseconds (default: one game tick ≈ 33 ms).</summary>
	[Export]
	public double StepRateMs { get; set; } = 33.3;

	/// <summary>Global runtime toggle from LevelLoader; when false the animator stays inert.</summary>
	public bool AnimationsEnabled { get; set; } = true;

	/// <summary>Global playback multiplier. Values above 1 run faster.</summary>
	public double PlaybackSpeedMultiplier { get; set; } = 1.0;

	/// <summary>
	/// Some HMP files contain only one transition row, usually already at the target
	/// pose.  Interpolate those rows over this duration instead of snapping 0 -> 100.
	/// </summary>
	[Export]
	public double SingleStepTransitionMs { get; set; } = 700.0;

	// ── Runtime state ─────────────────────────────────────────────────────────

	public HmpState CurrentState { get; private set; } = HmpState.Idle;
	public int      StepIndex    { get; private set; }

	private double _elapsedMs;
	private bool   _transitionForward = true;
	private bool   _smoothTransitionActive;
	private double _smoothTransitionElapsedMs;
	private double _smoothTransitionDurationMs;
	private HmpState _smoothTransitionCompleteState = HmpState.Idle;
	private readonly Dictionary<int, float> _smoothTransitionStartFractions = new();
	private readonly Dictionary<int, float> _smoothTransitionTargetFractions = new();

	// ── Public triggers ───────────────────────────────────────────────────────

	/// <summary>
	/// Triggers the open sequence: idle → opening → held.
	/// If already opening/held, has no effect.
	/// </summary>
	public void TriggerOpen()
	{
		if ( !AnimationsEnabled ) return;
		if ( CurrentState is HmpState.Opening or HmpState.Held ) return;
		var previousState = CurrentState;
		int previousStep = StepIndex;
		CurrentState = HmpState.Opening;
		StepIndex    = 0;
		_transitionForward = true;
		_elapsedMs   = 0;
		if ( TryBeginSmoothSingleStepTransition( previousState, previousStep, opening: true ) )
			return;

		ApplyCurrentStep();
	}

	/// <summary>
	/// Triggers the close sequence: held/opening → closing → idle.
	/// If already closing/idle, has no effect.
	/// </summary>
	public void TriggerClose()
	{
		if ( !AnimationsEnabled ) return;
		if ( CurrentState is HmpState.Closing or HmpState.Idle ) return;
		var previousState = CurrentState;
		int previousStep = StepIndex;
		CurrentState = HmpState.Closing;
		StepIndex    = GetStepCount( HmpState.Closing ) - 1;
		_transitionForward = false;
		_elapsedMs   = 0;
		if ( TryBeginSmoothSingleStepTransition( previousState, previousStep, opening: false ) )
			return;

		ApplyCurrentStep();
	}

	/// <summary>
	/// Immediately snaps to the held/open position.
	/// </summary>
	public void TriggerHeld()
	{
		if ( !AnimationsEnabled ) return;
		if ( CurrentState == HmpState.Held ) return;
		_smoothTransitionActive = false;
		CurrentState = HmpState.Held;
		StepIndex    = 0;
		_elapsedMs   = 0;
		ApplyCurrentStep();
	}

	/// <summary>
	/// Switch which table section the animator loops.
	/// section=2 (LOOPANIM 5 2 in RSE) → loop idle table (closed rest).
	/// section=3 (LOOPANIM 5 3 in RSE) → loop held table (open rest).
	/// Other values are ignored.
	/// </summary>
	public void LoopSection( int section )
	{
		if ( !AnimationsEnabled ) return;
		if ( section == 3 )
		{
			// RSE requested looping the open/held section.
			if ( CurrentState is HmpState.Opening ) return; // let transition finish
			_smoothTransitionActive = false;
			CurrentState = HmpState.Held;
			StepIndex    = 0;
			ApplyCurrentStep();
		}
		else
		{
			// RSE requested looping the idle/closed section (section==2 or default).
			if ( CurrentState is HmpState.Closing ) return; // let transition finish
			if ( CurrentState is HmpState.Idle ) return;    // already idle
			_smoothTransitionActive = false;
			CurrentState = HmpState.Idle;
			StepIndex    = 0;
			ApplyCurrentStep();
		}
	}

	// ── Godot lifecycle ───────────────────────────────────────────────────────

	public override void _Ready()
	{
		AddToGroup( "hmp_animators" );

		// Apply frame 0 immediately so the object shows the correct rest pose.
		if ( AnimationsEnabled && HmpData != null && AnimationService != null )
			ApplyCurrentStep();
	}

	public override void _Process( double delta )
	{
		if ( !AnimationsEnabled || HmpData == null || AnimationService == null || PartBindings.Count == 0 ) return;

		double speed = System.Math.Max( 0.01, PlaybackSpeedMultiplier );
		if ( _smoothTransitionActive )
		{
			_smoothTransitionElapsedMs += delta * 1000.0 * speed;
			float progress = (float)System.Math.Clamp(
				_smoothTransitionElapsedMs / System.Math.Max( 1.0, _smoothTransitionDurationMs ),
				0.0,
				1.0 );
			ApplySmoothTransition( progress );
			if ( progress >= 1.0f )
				CompleteSmoothTransition();
			return;
		}

		double stepRateMs = System.Math.Max( 0.1, StepRateMs );
		_elapsedMs += delta * 1000.0 * speed;
		if ( _elapsedMs < stepRateMs ) return;

		int stepsToAdvance = (int)System.Math.Floor( _elapsedMs / stepRateMs );
		_elapsedMs -= stepsToAdvance * stepRateMs;

		for ( int i = 0; i < stepsToAdvance; i++ )
			AdvanceStep();

		ApplyCurrentStep();
	}

	// ── Private helpers ───────────────────────────────────────────────────────

	private int GetStepCount( HmpState state ) => state switch
	{
		HmpState.Idle     => System.Math.Max( 1, HmpData!.IdleStepCount ),
		HmpState.Opening  => System.Math.Max( 1, HmpData!.TransitionStepCount ),
		HmpState.Held     => System.Math.Max( 1, HmpData!.HeldStepCount ),
		HmpState.Closing  => System.Math.Max( 1, HmpData!.TransitionStepCount ),
		_                 => 1,
	};

	private void AdvanceStep()
	{
		int count = GetStepCount( CurrentState );

		switch ( CurrentState )
		{
			case HmpState.Idle:
				StepIndex = ( StepIndex + 1 ) % count;
				break;

			case HmpState.Opening:
				StepIndex++;
				if ( StepIndex >= count )
				{
					CurrentState = HmpState.Held;
					StepIndex    = 0;
				}
				break;

			case HmpState.Held:
				// Loop held steps (or clamp at last step if count == 1).
				StepIndex = count > 1 ? ( StepIndex + 1 ) % count : 0;
				break;

			case HmpState.Closing:
				StepIndex--;
				if ( StepIndex < 0 )
				{
					CurrentState = HmpState.Idle;
					StepIndex    = 0;
				}
				break;
		}
	}

	private void ApplyCurrentStep()
	{
		if ( HmpData == null || AnimationService == null ) return;

		ApplyFractions( partIndex => GetFraction( CurrentState, StepIndex, partIndex ) );
	}

	private void ApplyFractions( System.Func<int, float> fractionForPart )
	{
		if ( AnimationService == null ) return;

		if ( PartBindings.Count <= 1 )
		{
			foreach ( var (metaNode, partIndex) in PartBindings )
				AnimationService.SeekAnimation( metaNode, ScaleHmpFractionToActiveDuration( metaNode, fractionForPart( partIndex ) ) );
			return;
		}

		// Multiple parts: batch all seeks so that companions sharing the same base mesh
		// (e.g. bridgem1/2/3 all animating bridge.MD2) combine their transforms in one
		// rebuild instead of each overwriting the previous.
		var batch = new System.Collections.Generic.List<(Node MetadataNode, float Fraction)>( PartBindings.Count );
		foreach ( var (metaNode, partIndex) in PartBindings )
			batch.Add( (metaNode, ScaleHmpFractionToActiveDuration( metaNode, fractionForPart( partIndex ) )) );

		AnimationService.SeekAnimationBatch( batch );
	}

	private float ScaleHmpFractionToActiveDuration( Node metadataNode, float fraction )
	{
		if ( AnimationService is IHmpAnimationTimebaseProvider timebaseProvider )
			fraction *= timebaseProvider.GetHmpActiveDurationScale( metadataNode );
		return Mathf.Clamp( fraction, 0f, 1f );
	}

	private bool TryBeginSmoothSingleStepTransition( HmpState previousState, int previousStep, bool opening )
	{
		if ( HmpData == null || HmpData.TransitionStepCount > 1 || PartBindings.Count == 0 )
			return false;

		_smoothTransitionStartFractions.Clear();
		_smoothTransitionTargetFractions.Clear();
		foreach ( var (_, partIndex) in PartBindings )
		{
			float start = GetCurrentPoseFraction( previousState, previousStep, partIndex );
			_smoothTransitionStartFractions[partIndex] = start;
			_smoothTransitionTargetFractions[partIndex] = GetSingleStepTransitionTargetFraction( opening, partIndex, start );
		}

		_smoothTransitionActive = true;
		_smoothTransitionElapsedMs = 0;
		_smoothTransitionDurationMs = System.Math.Max( 1.0, SingleStepTransitionMs );
		_smoothTransitionCompleteState = opening ? HmpState.Held : HmpState.Idle;
		ApplySmoothTransition( 0f );
		return true;
	}

	private float GetCurrentPoseFraction( HmpState state, int step, int partIndex )
	{
		if ( _smoothTransitionActive &&
		     _smoothTransitionStartFractions.TryGetValue( partIndex, out var start ) &&
		     _smoothTransitionTargetFractions.TryGetValue( partIndex, out var target ) )
		{
			float progress = (float)System.Math.Clamp(
				_smoothTransitionElapsedMs / System.Math.Max( 1.0, _smoothTransitionDurationMs ),
				0.0,
				1.0 );
			return Mathf.Lerp( start, target, SmoothStep( progress ) );
		}

		return GetFraction( state, step, partIndex );
	}

	private float GetSingleStepTransitionTargetFraction( bool opening, int partIndex, float start )
	{
		if ( HmpData == null )
			return opening ? 1f : 0f;

		if ( opening )
		{
			float target = HmpData.TransitionStepCount > 0
				? HmpData.GetTransitionFraction( HmpData.TransitionStepCount - 1, partIndex )
				: 1f;
			if ( System.Math.Abs( target - start ) > 0.0001f )
				return target;
			return HmpData.HeldStepCount > 0 ? HmpData.GetHeldFraction( 0, partIndex ) : 1f;
		}

		return HmpData.IdleStepCount > 0 ? HmpData.GetIdleFraction( 0, partIndex ) : 0f;
	}

	private void ApplySmoothTransition( float progress )
	{
		float eased = SmoothStep( progress );
		ApplyFractions( partIndex =>
		{
			_smoothTransitionStartFractions.TryGetValue( partIndex, out var start );
			if ( !_smoothTransitionTargetFractions.TryGetValue( partIndex, out var target ) )
				target = start;
			return Mathf.Lerp( start, target, eased );
		} );
	}

	private void CompleteSmoothTransition()
	{
		_smoothTransitionActive = false;
		_smoothTransitionStartFractions.Clear();
		_smoothTransitionTargetFractions.Clear();
		CurrentState = _smoothTransitionCompleteState;
		StepIndex = 0;
		_elapsedMs = 0;
		ApplyCurrentStep();
	}

	private static float SmoothStep( float value )
	{
		float t = Mathf.Clamp( value, 0f, 1f );
		return t * t * ( 3f - 2f * t );
	}

	private float GetFraction( HmpState state, int step, int partIndex ) => state switch
	{
		HmpState.Idle     => HmpData!.GetIdleFraction( step, partIndex ),
		HmpState.Opening  => HmpData!.GetTransitionFraction( step, partIndex ),
		HmpState.Held     => HmpData!.GetHeldFraction( step, partIndex ),
		HmpState.Closing  => HmpData!.GetTransitionFraction( step, partIndex ),
		_                 => 0f,
	};
}
