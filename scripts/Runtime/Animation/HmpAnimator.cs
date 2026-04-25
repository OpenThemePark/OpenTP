using Godot;
using System.Collections.Generic;

/// <summary>
/// Drives M-file compact animations from an HMP per-frame state table.
///
/// Attached as a child of the obstacle/feature Node3D by LevelLoader when an HMP
/// file is found alongside the meshes.  Steps through the HMP idle table by default,
/// mapping each part's byte value (0..TotalFrames) to a normalised animation fraction
/// and calling <see cref="LevelLoader.SeekAnimation"/> to position each M-file.
///
/// State machine:
///   Idle     — loop through IdleTable steps, calling SeekAnimation each step
///   Opening  — play TransitionTable once forward
///   Held     — loop HeldTable (or hold last step)
///   Closing  — play TransitionTable in reverse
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

	// ── Runtime state ─────────────────────────────────────────────────────────

	public HmpState CurrentState { get; private set; } = HmpState.Idle;
	public int      StepIndex    { get; private set; }

	private double _elapsedMs;
	private bool   _transitionForward = true;

	// ── Public triggers ───────────────────────────────────────────────────────

	/// <summary>
	/// Triggers the open sequence: idle → opening → held.
	/// If already opening/held, has no effect.
	/// </summary>
	public void TriggerOpen()
	{
		if ( !AnimationsEnabled ) return;
		if ( CurrentState is HmpState.Opening or HmpState.Held ) return;
		CurrentState = HmpState.Opening;
		StepIndex    = 0;
		_transitionForward = true;
		_elapsedMs   = 0;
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
		CurrentState = HmpState.Closing;
		StepIndex    = GetStepCount( HmpState.Closing ) - 1;
		_transitionForward = false;
		_elapsedMs   = 0;
		ApplyCurrentStep();
	}

	/// <summary>
	/// Immediately snaps to the held/open position.
	/// </summary>
	public void TriggerHeld()
	{
		if ( !AnimationsEnabled ) return;
		if ( CurrentState == HmpState.Held ) return;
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
			CurrentState = HmpState.Held;
			StepIndex    = 0;
			ApplyCurrentStep();
		}
		else
		{
			// RSE requested looping the idle/closed section (section==2 or default).
			if ( CurrentState is HmpState.Closing ) return; // let transition finish
			if ( CurrentState is HmpState.Idle ) return;    // already idle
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

		if ( PartBindings.Count <= 1 )
		{
			foreach ( var (metaNode, partIndex) in PartBindings )
				AnimationService.SeekAnimation( metaNode, GetFraction( CurrentState, StepIndex, partIndex ) );
			return;
		}

		// Multiple parts: batch all seeks so that companions sharing the same base mesh
		// (e.g. bridgem1/2/3 all animating bridge.MD2) combine their transforms in one
		// rebuild instead of each overwriting the previous.
		var batch = new System.Collections.Generic.List<(Node MetadataNode, float Fraction)>( PartBindings.Count );
		foreach ( var (metaNode, partIndex) in PartBindings )
			batch.Add( (metaNode, GetFraction( CurrentState, StepIndex, partIndex )) );

		AnimationService.SeekAnimationBatch( batch );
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
