using Godot;

/// <summary>
/// Drives RSE-controlled obstacle state for a single obstacle WAD node.
///
/// Attached as a child of the obstacle Node3D by LevelLoader when an RSE script
/// is found alongside the obstacle meshes.
///
/// Responsibilities:
///   - Holds a reference to the LevelLoader that owns the compact animation states.
///   - Exposes <see cref="ParkOpen"/> to trigger the gate/obstacle open animation.
///   - Calls the RSE open command when a script is attached, rather than starting every
///     RSE-controlled compact-animation sidecar independently.
///
/// Usage (from Main or other game logic):
///   obstacleNode.GetNode&lt;ObstacleController&gt;("ObstacleController").ParkOpen = true;
///
/// Or iterate all obstacles:
///   foreach (var oc in GetTree().GetNodesInGroup("obstacle_controllers").Cast&lt;ObstacleController&gt;())
///       oc.ParkOpen = isOpen;
/// </summary>
public partial class ObstacleController : Node
{
	/// <summary>Set by LevelLoader before AddChild.</summary>
	internal ILevelAnimationService? AnimationService { get; init; }

	private bool _parkOpen;
	private bool _triggered;

	/// <summary>
	/// Set to true when the park opens.  On the rising edge (false → true), triggers
	/// the obstacle open animation once.  Closing (true → false) is not animated yet —
	/// that requires the full RSE VM.
	/// </summary>
	[Export]
	public bool ParkOpen
	{
		get => _parkOpen;
		set
		{
			bool rising = !_parkOpen && value;
			_parkOpen = value;
			if ( rising ) TriggerOpen();
		}
	}

	public override void _Ready()
	{
		AddToGroup( "obstacle_controllers" );
	}

	private void TriggerOpen()
	{
		if ( _triggered || AnimationService == null ) return;
		_triggered = true;

		var parent = GetParent() as Node3D;
		if ( parent == null ) return;

		// The RSE VM owns clip selection and sequencing. Never start every sidecar here.
		var rseVm = parent.GetNodeOrNull<GodotRideVM>( $"{parent.Name}_rse" );
		if ( rseVm != null )
		{
			if ( !rseVm.RequestOpen() )
				GD.PushWarning( $"[ObstacleController] RSE object '{parent.Name}' has no open-command variables." );
			return;
		}

		// Prefer HmpAnimator if one is attached (HMP-driven without RSE VM).
		var hmpAnim = parent.GetNodeOrNull<HmpAnimator>( $"{parent.Name}_hmp" );
		if ( hmpAnim != null )
		{
			hmpAnim.TriggerOpen();
			return;
		}

		AnimationService.TriggerObstacleAnimation( parent );
	}

	/// <summary>
	/// Resets state so the obstacle can be triggered again (e.g. after a park close/reopen).
	/// Not used automatically — call manually if you implement close animation.
	/// </summary>
	public void Reset()
	{
		_triggered = false;
	}
}
