namespace OpenTP.Simulation.Advisor;

/// <summary>
/// Exact 0x18-byte logical payload built by Advisor_BuildMessage at 0071a930.
/// Padding bytes are intentionally not modeled.
/// </summary>
public sealed record AdvisorMessage(
	ushort SubjectId,
	uint ContextValue04,
	uint ContextValue08,
	int ResponseId,
	int Priority,
	byte Active = 1,
	byte FilterFlag = 0,
	byte HasExplicitPriority = 0 );

/// <summary>
/// Confirmed fields of a 0x38-byte response descriptor in DAT_009de020.
/// Variant fields are consumed by Advisor_UpdateScheduler (00718190).
/// </summary>
public readonly record struct AdvisorResponseDescriptor(
	int Type,
	byte MaxQueuedCount = 0,
	int VariantCount = 0,
	int VariantSelectionMode = 0 );

/// <summary>
/// Eight-slot insertion/replacement core from Advisor_QueueMessage (00718820)
/// and Advisor_FindReplacementSlot (00718e90). The filter is injected because
/// its exact pure control flow is ported separately while its external state
/// producers and descriptor-table loader are not yet connected.
/// </summary>
public sealed class AdvisorQueueCore
{
	public const int Capacity = 8;

	private readonly AdvisorMessage?[] _slots = new AdvisorMessage?[Capacity];
	private readonly Func<int, byte, bool> _passesResponseFilter;
	private readonly Func<int, AdvisorResponseDescriptor?> _resolveResponse;

	public AdvisorQueueCore(
		Func<int, byte, bool> passesResponseFilter,
		Func<int, AdvisorResponseDescriptor?> resolveResponse )
	{
		_passesResponseFilter = passesResponseFilter ?? throw new ArgumentNullException( nameof(passesResponseFilter) );
		_resolveResponse = resolveResponse ?? throw new ArgumentNullException( nameof(resolveResponse) );
	}

	public int Count => _slots.Count( message => message is { Active: not 0 } );
	public IReadOnlyList<AdvisorMessage?> Slots => _slots;
	public AdvisorMessage? LastSpecialMessage { get; private set; }
	public bool PresentationActive { get; set; }
	public int? CurrentResponseId { get; private set; }

	/// <summary>
	/// Returns the original function's low-byte success result. A full queue with
	/// insufficient incoming priority still returns true when a replaceable slot exists.
	/// </summary>
	public bool TryQueue( AdvisorMessage incoming )
	{
		var descriptor = _resolveResponse( incoming.ResponseId );
		if ( descriptor is { Type: 1 } )
			LastSpecialMessage = incoming;

		if ( !_passesResponseFilter( incoming.ResponseId, incoming.FilterFlag ) )
			return false;

		for ( int i = 0; i < Capacity; i++ )
		{
			if ( _slots[i] is not { Active: not 0 } )
			{
				_slots[i] = incoming;
				UpdateCurrentResponse( incoming.ResponseId );
				return true;
			}
		}

		int replacement = FindLowestReplaceableSlot();
		if ( replacement < 0 )
			return false;

		int existingPriority = _slots[replacement] is { Active: not 0 } existing
			? existing.Priority
			: -1;
		int incomingPriority = incoming.Active != 0 ? incoming.Priority : -1;
		if ( existingPriority < incomingPriority )
			_slots[replacement] = incoming;

		UpdateCurrentResponse( incoming.ResponseId );
		return true;
	}

	public void Deactivate( int slotIndex )
	{
		if ( (uint)slotIndex >= Capacity )
			throw new ArgumentOutOfRangeException( nameof(slotIndex) );
		if ( _slots[slotIndex] is { } message )
			_slots[slotIndex] = message with { Active = 0 };
	}

	public void Clear()
	{
		Array.Clear( _slots );
		LastSpecialMessage = null;
		CurrentResponseId = null;
	}

	private int FindLowestReplaceableSlot()
	{
		int result = -1;
		for ( int i = 0; i < Capacity; i++ )
		{
			var message = _slots[i];
			if ( message is not { Active: not 0 } )
				continue;
			var descriptor = _resolveResponse( message.ResponseId );
			if ( descriptor is null || descriptor.Value.Type == 8 )
				continue;
			if ( result < 0 || message.Priority < _slots[result]!.Priority )
				result = i;
		}
		return result;
	}

	private void UpdateCurrentResponse( int responseId )
	{
		if ( PresentationActive )
			CurrentResponseId = responseId;
	}
}
