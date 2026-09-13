namespace OpenTP.Simulation.Visitors;

/// <summary>
/// The seven weights read by Game.exe:006101e0. The executable truncates every
/// weight to 16 bits before calculating the weighted average.
/// </summary>
public sealed record PersonCosWeights(
	ushort Distance,
	ushort Queue,
	ushort Excitement,
	ushort Thirst,
	ushort Hunger,
	ushort Toilet,
	ushort Illness )
{
	/// <summary>PeepInfo.DecisionVar*Weight values from Data/levels/Standard.sam.</summary>
	public static PersonCosWeights OriginalStandard { get; } = new( 1, 1, 1, 2, 2, 2, 2 );
}

/// <summary>
/// Inputs to the arithmetic core of Person_COS_Score. Entity lookup, eligibility
/// guards and the later price/weather/history modifiers remain outside this core.
/// </summary>
public sealed record PersonCosCoreInput(
	int PersonTileX,
	int PersonTileY,
	int AttractionTileX,
	int AttractionTileY,
	short NearbyEffectDivisor,
	int QueueCount,
	int Capacity,
	bool IsWithinQueueRange,
	byte ExcitementPreference,
	byte AttractionExcitement,
	bool UsesExcitement,
	byte Thirst,
	byte ThirstEffect,
	byte Hunger,
	byte HungerEffect,
	byte Toilet,
	byte Illness,
	bool AppliesToiletAndIllness );

public sealed record PersonCosComponents(
	uint Distance,
	uint Queue,
	uint Excitement,
	uint Thirst,
	uint Hunger,
	uint Toilet,
	uint Illness );

public sealed record PersonCosCoreResult( uint Score, PersonCosComponents Components );

/// <summary>
/// Instruction-faithful port of the confirmed seven-factor arithmetic block in
/// Person_COS_Score (Game.exe:006101e0). Constants and tables are copied from
/// Game.exe:0093e5e8 and Game.exe:0093e664; no fitted or invented curve is used.
/// </summary>
public static class PersonCosScore
{
	private const int DistanceNormalizationSquared = 0x1c2;

	private static readonly byte[] NeedEffectTable =
	{
		  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,   0,
		  0,  0,  1,  2,  5,  7, 11, 15, 20, 25,  31,
		  0,  0,  1,  4,  7, 11, 16, 21, 28, 36,  44,
		  0,  0,  2,  4,  8, 13, 19, 26, 35, 44,  54,
		  0,  0,  2,  5, 10, 15, 22, 30, 40, 51,  63,
		  0,  0,  2,  6, 11, 17, 25, 34, 45, 57,  70,
		  0,  0,  3,  6, 12, 19, 27, 37, 49, 62,  77,
		  0,  0,  3,  7, 13, 20, 30, 40, 53, 67,  83,
		  0,  0,  3,  8, 14, 22, 32, 43, 57, 72,  89,
		  0,  0,  3,  8, 15, 23, 34, 46, 60, 76,  94,
		  0,  1,  4,  9, 16, 25, 36, 49, 64, 81, 100,
	};

	private static readonly byte[] FacilityNeedTable =
	{
		0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 5, 10, 20, 30, 40, 50, 60, 75, 90, 100,
	};

	public static ReadOnlySpan<byte> ExtractedNeedEffectTable => NeedEffectTable;
	public static ReadOnlySpan<byte> ExtractedFacilityNeedTable => FacilityNeedTable;

	public static PersonCosCoreResult ScoreCore( PersonCosCoreInput input, PersonCosWeights weights )
	{
		int dx = input.AttractionTileX - input.PersonTileX;
		int dy = input.AttractionTileY - input.PersonTileY;
		int squaredDistance = dx * dx + dy * dy;
		uint distancePenalty = unchecked((uint)(squaredDistance * 100) / DistanceNormalizationSquared);
		if ( distancePenalty > 100 )
			distancePenalty = 100;
		uint distance = 100 - distancePenalty;
		if ( input.NearbyEffectDivisor != 0 )
			distance /= unchecked((uint)(int)input.NearbyEffectDivisor);

		uint queue;
		ushort queueWeight;
		if ( input.IsWithinQueueRange )
		{
			int capacity = input.Capacity == 0 ? 1 : input.Capacity;
			queue = unchecked(100u - (uint)(input.QueueCount * 100) / (uint)(capacity * 4));
			queueWeight = weights.Queue;
		}
		else
		{
			queue = 0;
			queueWeight = 0;
		}

		int excitementDifference = Math.Abs( input.ExcitementPreference - input.AttractionExcitement );
		excitementDifference = Math.Clamp( excitementDifference, 0, 50 );
		uint excitement = unchecked((uint)(100 - excitementDifference * 2));
		ushort excitementWeight = input.UsesExcitement ? weights.Excitement : (ushort)0;

		uint thirst = NeedEffectTable[(input.ThirstEffect / 10) * 11 + input.Thirst / 10];
		uint hunger = NeedEffectTable[(input.HungerEffect / 10) * 11 + input.Hunger / 10];
		uint toilet = input.AppliesToiletAndIllness ? FacilityNeedTable[(input.Toilet + 4) / 5] : 0u;
		uint illness = input.AppliesToiletAndIllness ? FacilityNeedTable[(input.Illness + 4) / 5] : 0u;

		uint denominator = unchecked((uint)weights.Distance + weights.Thirst + weights.Hunger +
			weights.Toilet + weights.Illness + excitementWeight + queueWeight);
		if ( denominator == 0 )
			throw new DivideByZeroException( "Person_COS_Score requires at least one active weight." );

		uint numerator = unchecked(
			(uint)excitementWeight * excitement +
			(uint)weights.Distance * distance +
			(uint)queueWeight * queue +
			(uint)weights.Illness * illness +
			(uint)weights.Toilet * toilet +
			(uint)weights.Hunger * hunger +
			(uint)weights.Thirst * thirst );

		return new PersonCosCoreResult(
			numerator / denominator,
			new PersonCosComponents( distance, queue, excitement, thirst, hunger, toilet, illness ) );
	}
}
