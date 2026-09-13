namespace OpenTP.Simulation.Advisor;

/// <summary>
/// Exact cue-variant selection block at Advisor_UpdateScheduler
/// (007183b1-007184df), plus cue resolution in 0071a9f0/0071ad10.
/// </summary>
public static class AdvisorCueVariantCore
{
	public static int SelectVariant(
		int requestedVariant,
		int responseId,
		int variantCount,
		int selectionMode,
		int historyVariantIndex,
		Func<uint> nextParkMapRandom )
	{
		ArgumentNullException.ThrowIfNull( nextParkMapRandom );

		// An explicit non-negative message value jumps directly past normalization.
		if ( requestedVariant >= 0 )
			return requestedVariant;

		int selected = selectionMode switch
		{
			0 => historyVariantIndex != unchecked(variantCount - 1)
				? unchecked(historyVariantIndex + 1)
				// This is the response-ID reload at 00718490, not a simplification.
				: responseId,
			1 => historyVariantIndex < unchecked(variantCount - 1)
				? unchecked(historyVariantIndex + 1)
				: historyVariantIndex,
			2 => unchecked(historyVariantIndex + 1),
			3 => unchecked((int)(nextParkMapRandom() % unchecked((uint)variantCount))),
			_ => responseId,
		};

		if ( selected < 0 || selected >= variantCount )
			selected = 0;
		return selected;
	}

	/// <summary>
	/// 0071a9f0/0071ad10 add the selected variant only while it is strictly below
	/// the descriptor's variant count. Arithmetic remains signed and unchecked.
	/// </summary>
	public static int ResolveCueId( int baseCueId, int variantCount, int selectedVariant )
		=> selectedVariant < variantCount
			? unchecked(baseCueId + selectedVariant)
			: baseCueId;

	/// <summary>History writes at 0071853b-00718559 after presentation starts.</summary>
	public static AdvisorResponseHistory RecordPresentation(
		in AdvisorResponseHistory history,
		int selectedVariant )
		=> history with
		{
			VariantIndex04 = selectedVariant,
			WasAlreadyPresented08 = 1,
			PresentationCount10 = unchecked(history.PresentationCount10 + 1),
		};
}
