namespace OpenTP;

/// <summary>
/// Explicit opt-in extension of the existing optional TOUR host. The legacy host
/// cannot safely copy an independent cc-byte context over a live scheduler image.
/// Implementations must use the supplied live context for every field access,
/// publish constructor owner +9c at its original store, and publish result +48
/// immediately, including during callbacks. No snapshot copy-back is permitted.
/// </summary>
public interface IRseNativeTourRuntimeHost : IRseTourRuntimeHost
{
    /// <summary>Side-effect-free admission of context, selector and all required engine services.
    /// Throw before dispatch effects if the same live image cannot be used.</summary>
    void AdmitNativeTour(RseNativeInstructionContext context, uint rawSelector);

    /// <summary>Synchronous native boundary. Raw selector is operand0, scalars are
    /// signed low16 unless exact tag40, variables remain lazy. PC already names
    /// the successor, as at the first original engine callback. The host owns
    /// proven TOUR command execution, not a second VM or scheduler.</summary>
    void ExecuteNativeTour(RseNativeInstructionContext context, RseTourOperands operands);
}
