using Godot;

/// <summary>
/// Optional bridge for HMP normalized poses that need the native descriptor's active interval.
/// Non-HMP seeks continue to use their authored keyframe timeline.
/// </summary>
public interface IHmpAnimationTimebaseProvider
{
	float GetHmpActiveDurationScale( Node metadataNode );
}
