namespace OpenTP;

public interface IRseRuntimeHost
{
	bool IsAnimationBusy { get; }

	void FlushAnimation( int animationId, int channel );

	void LoopAnimation( int animationId, int section, int channel );

	void TriggerAnimation( int animationId, int segment, int direction, int channel );

	void EmitEvent( int eventType, int param, int value, bool isExtended );
}
