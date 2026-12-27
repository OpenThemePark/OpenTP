namespace OpenTP.Simulation.Advisor;

/// <summary>
/// Per-response state read by Advisor_PassesQueueFilter (Game.exe:00718b40)
/// from the stride-0x14 table at global save +0x14f0 (0042a3b0, 0071832e).
/// Names intentionally retain offsets where the wider meaning is not confirmed.
/// </summary>
public readonly record struct AdvisorResponseHistory(
	int VariantIndex04,
	byte WasAlreadyPresented08,
	int SlapCount0C,
	int PresentationCount10 );

/// <summary>
/// One 0x18-byte MessageGroups record loaded from Advisor.sam. The four timing
/// values occupy +0x00..+0x0c, followed by SayOnlyOnce and DiscardAfterSlaps.
/// </summary>
public readonly record struct AdvisorMessageGroup(
	uint MinTimeSameMessage1,
	uint MinTimeSameMessage2,
	uint MinTimeSameMessage3,
	uint MinTimeSameMessageX,
	int SayOnlyOnce,
	int DiscardAfterSlaps )
{
	public uint ResolveRepeatThreshold( int selector ) => selector switch
	{
		0 => MinTimeSameMessage1,
		1 => MinTimeSameMessage2,
		2 => MinTimeSameMessage3,
		_ => MinTimeSameMessageX,
	};
}

/// <summary>
/// Inputs that 00718b40 obtains from globals and other subsystems. Keeping them
/// explicit prevents a guessed clock, campaign state, or advisor history model.
/// </summary>
public readonly record struct AdvisorQueueFilterInput(
	int ResponseId,
	byte FilterFlag,
	bool AllowResponseTypeOne,
	bool TimingGateEnabled,
	uint CurrentTimingValue,
	bool PresentationActive,
	AdvisorResponseDescriptor? Descriptor,
	AdvisorResponseHistory History,
	AdvisorMessageGroup MessageGroup,
	IReadOnlyList<AdvisorMessage?> QueueSlots );

/// <summary>
/// Exact branch and comparison order of Advisor_PassesQueueFilter (00718b40).
/// Descriptor loading and the producers of timing/history values remain outside
/// this core until their original storage and cadence are fully reproduced.
/// </summary>
public static class AdvisorQueueFilterCore
{
	public static bool Passes( in AdvisorQueueFilterInput input )
	{
		if ( input.QueueSlots.Count != AdvisorQueueCore.Capacity )
			throw new ArgumentException( "The original advisor filter always scans exactly eight queue slots.", nameof(input) );

		var descriptor = input.Descriptor;
		if ( !input.AllowResponseTypeOne && descriptor is { Type: 1 } )
			return false;

		if ( input.TimingGateEnabled )
		{
			uint threshold = input.MessageGroup.ResolveRepeatThreshold(
				input.History.PresentationCount10 );
			if ( input.CurrentTimingValue < threshold )
				return false;
		}

		if ( input.FilterFlag == 0 && !input.PresentationActive )
		{
			if ( input.MessageGroup.SayOnlyOnce != 0 && input.History.WasAlreadyPresented08 != 0 )
				return false;

			int discardAfterSlaps = input.MessageGroup.DiscardAfterSlaps;
			if ( discardAfterSlaps != 0 && discardAfterSlaps <= input.History.SlapCount0C )
				return false;
		}

		int queuedCount = 0;
		for ( int i = 0; i < AdvisorQueueCore.Capacity; i++ )
		{
			var queued = input.QueueSlots[i];
			if ( queued is { Active: not 0 } && queued.ResponseId == input.ResponseId )
				queuedCount++;
		}

		// Advisor_GetMaxQueuedCount returns zero for a missing descriptor, which
		// rejects even the first occurrence because 0 <= queuedCount.
		int maximumQueuedCount = descriptor?.MaxQueuedCount ?? 0;
		if ( maximumQueuedCount <= queuedCount )
			return false;

		if ( !input.PresentationActive && descriptor is { VariantSelectionMode: 0 } &&
			input.History.VariantIndex04 == unchecked(descriptor.Value.VariantCount - 1) )
			return false;

		return true;
	}
}
