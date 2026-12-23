namespace OpenTP;

/// <summary>
/// Explicit live-image engine boundary for 004022a7 -> 004df610. This is a
/// request/returned-duration contract, not an animation renderer or frame tick.
/// No production implementation is installed by the single-instruction VM.
/// </summary>
public interface IRseNativeAnimationRuntimeHost
{
    /// <summary>
    /// Passive admission only: reject missing/unqualified services before VM effects.
    /// The host must implement the original model/animation/section/flags/speed/channel
    /// contract and preserve callback writes to this exact live context image.
    /// </summary>
    void AdmitNativeAnimation(RseNativeInstructionContext context, RseOpcode opcode);

    /// <summary>
    /// Original six cdecl argument words, in order: resolved model pointer,
    /// animation ID, section index, flags (TRIGANIM/WAIT=0 / LOOP=1), binary32
    /// speed bits, channel (these opcode forms use0). Return the full native EAX duration word.
    /// Caller owns real resources, queueing, timing and frame advancement; this
    /// request must not fabricate renderer parity or advance a frame per VM poll.
    /// </summary>
    uint RequestNativeAnimation(RseNativeInstructionContext context, uint model,
        int animationId, int sectionIndex, uint flags, uint speedBits, uint channel);
}
