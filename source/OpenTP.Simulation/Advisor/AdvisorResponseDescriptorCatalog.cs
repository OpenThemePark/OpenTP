namespace OpenTP.Simulation.Advisor;

/// <summary>
/// One 0x38-byte record reconstructed from Advisor_InitResponseDescriptors
/// (Game.exe:00729530). Fields without confirmed semantics retain their offsets.
/// </summary>
public readonly record struct AdvisorResponseDescriptorEntry(
	uint InitializationState,
	int ResponseId,
	int Type,
	int Mode,
	uint ScoreFunctionAddress,
	uint Value14,
	uint Value18,
	uint Value1C,
	byte MaxQueuedCount,
	uint BaseCueId,
	int VariantCount,
	int VariantSelectionMode,
	int Value30,
	int InitialResolvedIndex34 )
{
	public AdvisorResponseDescriptor QueueDescriptor => new(
		Type,
		MaxQueuedCount,
		VariantCount,
		VariantSelectionMode );
}

/// <summary>
/// Exact static descriptor words produced by the straight-line initializer at
/// 00729530. Advisor_LoadSAM later mutates +0x34 through 0073d480; this catalog
/// deliberately exposes the pre-load index separately and does not guess that
/// post-processing.
/// </summary>
public static partial class AdvisorResponseDescriptorCatalog
{
	public const int Count = 0x299;
	public const int Stride = 0x38;
	public const int DWordsPerDescriptor = Stride / 4;
	public const int InvalidResponseId = 0x285;
	public const string SourceTableSha256 = "2f3e6f76ecf6537130f7789b2a66a620f67fc85ec0a62a0fc92e2e682504c594";

	static AdvisorResponseDescriptorCatalog()
	{
		if ( DescriptorWords.Length != Count * DWordsPerDescriptor )
			throw new InvalidOperationException( "The extracted advisor descriptor table has an invalid size." );
	}

	public static AdvisorResponseDescriptorEntry GetByIndex( int index )
	{
		if ( (uint)index >= Count )
			throw new ArgumentOutOfRangeException( nameof(index) );

		int word = index * DWordsPerDescriptor;
		return new AdvisorResponseDescriptorEntry(
			DescriptorWords[word],
			unchecked((int)DescriptorWords[word + 1]),
			unchecked((int)DescriptorWords[word + 2]),
			unchecked((int)DescriptorWords[word + 3]),
			DescriptorWords[word + 4],
			DescriptorWords[word + 5],
			DescriptorWords[word + 6],
			DescriptorWords[word + 7],
			unchecked((byte)DescriptorWords[word + 8]),
			DescriptorWords[word + 9],
			unchecked((int)DescriptorWords[word + 10]),
			unchecked((int)DescriptorWords[word + 11]),
			unchecked((int)DescriptorWords[word + 12]),
			unchecked((int)DescriptorWords[word + 13]) );
	}

	/// <summary>
	/// Exact lookup order of Advisor_FindResponseDescriptor (0071b770): reject
	/// 0x285, scan in table order, and stop before testing the state-2 sentinel.
	/// </summary>
	public static AdvisorResponseDescriptorEntry? Find( int responseId )
	{
		if ( responseId == InvalidResponseId )
			return null;

		for ( int i = 0; i < Count; i++ )
		{
			var entry = GetByIndex( i );
			if ( entry.InitializationState == 2 )
				return null;
			if ( entry.ResponseId == responseId )
				return entry;
		}
		return null;
	}

	public static AdvisorResponseDescriptor? FindQueueDescriptor( int responseId )
		=> Find( responseId )?.QueueDescriptor;
}
