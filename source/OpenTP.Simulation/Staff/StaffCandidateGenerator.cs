namespace OpenTP.Simulation.Staff;

public enum SimulationStaffRole
{
	Handyman,
	Gardener,
	Mechanic,
	Entertainer,
	Guard,
	Researcher,
}

public sealed record StaffAgencyTier(
	int RequiredPromotionLevel,
	int InitialWageModifier,
	int InitialExperienceModifier,
	int MotivationGainModifier = 0,
	int MotivationLossModifier = 0,
	int HappinessRecuperationModifier = 0,
	int RecuperationModifier = 0 );

/// <summary>World 00507657, 0050770b and 005068f0. The unsigned byte is capped after subtraction.</summary>
public abstract record WorldStaffPay( int AverageGrade, int PayMultiplier, int[] BaseWages )
{
	public int Grade( uint roll ) => Math.Min( 4, (int)unchecked((byte)(AverageGrade + (int)(roll % 3) - 1)) );
	public int Wage( int grade ) => BaseWages[grade] * PayMultiplier;
}

public sealed record WorldMechanicSettings( int AverageGrade, int PayMultiplier, int[] BaseWages,
	int[] WorkDuration ) : WorldStaffPay( AverageGrade, PayMultiplier, BaseWages );

public sealed record StaffCandidateTuning(
	IReadOnlyDictionary<SimulationStaffRole, int> AverageExperience,
	IReadOnlyDictionary<SimulationStaffRole, int> MaximumExpectedWage,
	int ExperienceVariation,
	int MaximumExperience,
	int StaffTimeoutTime,
	IReadOnlyList<StaffAgencyTier> Agencies,
	StaffMotivationTuning? Motivation = null )
{
	public OpenTP.Simulation.Research.WorldResearchSettings? WorldResearch { get; init; }
	public WorldMechanicSettings? WorldMechanics { get; init; }

	internal WorldStaffPay? PayScale( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Researcher => WorldResearch,
		SimulationStaffRole.Mechanic => WorldMechanics,
		_ => null,
	};

	/// <summary>Values authored in Data/levels/Standard.sam.</summary>
	public static StaffCandidateTuning OriginalStandard { get; } = new(
		new Dictionary<SimulationStaffRole, int>
		{
			[SimulationStaffRole.Handyman] = 20_000,
			[SimulationStaffRole.Gardener] = 20_000, // Game.exe deliberately reuses the handyman global.
			[SimulationStaffRole.Mechanic] = 18_000,
			[SimulationStaffRole.Entertainer] = 15_000,
			[SimulationStaffRole.Guard] = 20_000,
			[SimulationStaffRole.Researcher] = 15_000,
		},
		new Dictionary<SimulationStaffRole, int>
		{
			[SimulationStaffRole.Handyman] = 80,
			[SimulationStaffRole.Gardener] = 80,
			[SimulationStaffRole.Mechanic] = 250,
			[SimulationStaffRole.Entertainer] = 100,
			[SimulationStaffRole.Guard] = 180,
			[SimulationStaffRole.Researcher] = 300,
		},
		ExperienceVariation: 15_000,
		MaximumExperience: 100_000,
		StaffTimeoutTime: 120,
		Agencies: new StaffAgencyTier[]
		{
			new( 0, 10, 10, 6, 6, 10, 10 ),
			new( 1, 20, 60, 7, 7, 20, 20 ),
			new( 2, 30, 30, 8, 8, 30, 30 ),
			new( 3, 50, 50, 9, 9, 50, 50 ),
		},
		Motivation: new( 5, 2, 1f, 3f, .2f, .75f ) { Rest = new( 1, 2, 2, 50, 10, 10 ) } );
}

public interface ICrtRandom
{
	int Next();
}

/// <summary>
/// Microsoft C runtime rand() used by Game.exe. Startup function 006a1400 seeds
/// it once from Win32 GetTickCount through _srand (00870d2b).
/// </summary>
public sealed class MsvcRandom : ICrtRandom
{
	private uint _state;

	public MsvcRandom( uint seed ) => _state = seed;

	public uint State => _state;

	public int Next()
	{
		_state = unchecked(_state * 0x343fdu + 0x269ec3u);
		return (int)((_state >> 16) & 0x7fff);
	}
}

public interface IParkMapRandom
{
	uint Next();
}

/// <summary>
/// Port of ParkMap_NextRandom (Game.exe:006493e0). Its state lives at
/// ParkMap+0x1eab3c, is initialized by 00648070, and is saved as mRandomSeed.
/// </summary>
public sealed class ParkMapRandom : IParkMapRandom
{
	// 006493e0. Visitors and TOUR consume the same ParkMap+1eab3c cell.
	// Keep the cell alive while restoring a park with a registered flight.
	public OpenTP.Simulation.FlyingRides.FlyingRideMapRandomState Cell { get; }
	public ParkMapRandom( uint seed ) => Cell = new( seed );
	public uint State => Cell.State;
	public uint Next() => unchecked((uint)Cell.Next());

}

/// <summary>
/// The four random values consumed at distinct points of Staff_InitSlot.
/// TimeoutRoll must be captured after sprite selection, experience generation,
/// and the variable-length unique-name loop in 006300f0.
/// </summary>
public readonly record struct StaffInitRandomValues(
	int AgencyRoll,
	uint SpriteRoll,
	uint ExperienceRoll,
	uint TimeoutRoll );

public sealed record StaffCandidate(
	SimulationStaffRole Role,
	int AgencyTier,
	int SpriteId,
	int SpriteVariant,
	int Experience,
	int MonthlyWage,
	int Timeout )
{
	public int? WorldGrade { get; init; }
}

/// <summary>
/// Pure arithmetic port of Staff_InitSlot (Game.exe:006302c0),
/// Staff_PickSpriteVariant (006902f0), and Staff_ComputeMonthlyWage (0062cd30).
/// Random ownership remains outside this class because the original interleaves
/// the global CRT stream with the serialized ParkMap stream and name generation.
/// </summary>
public sealed class StaffCandidateGenerator
{
	private readonly StaffCandidateTuning _tuning;

	public StaffCandidateGenerator( StaffCandidateTuning tuning ) => _tuning = tuning;

	public StaffCandidate Generate(
		SimulationStaffRole role,
		int promotionLevel,
		uint spriteVariantCount,
		StaffInitRandomValues random )
	{
		if ( _tuning.PayScale( role ) is { } world )
		{
			int grade = world.Grade( random.ExperienceRoll );
			return new StaffCandidate( role, 0, role == SimulationStaffRole.Mechanic ? 6 : 8, (int)((random.SpriteRoll >> 2) % spriteVariantCount),
				0, world.Wage( grade ), (int)(random.TimeoutRoll % ((uint)_tuning.StaffTimeoutTime >> 1)) +
				_tuning.StaffTimeoutTime ) { WorldGrade = grade };
		}

		int agencyCount = CountUnlockedAgencies( promotionLevel );
		int tier = random.AgencyRoll % agencyCount;
		var agency = _tuning.Agencies[tier];

		int averageExperience = _tuning.AverageExperience[role];
		int experience = unchecked(averageExperience +
			(int)(random.ExperienceRoll % (uint)_tuning.ExperienceVariation) -
			_tuning.ExperienceVariation / 2);
		if ( agency.InitialExperienceModifier != 0 && experience != 0 )
			experience = unchecked(experience +
				agency.InitialExperienceModifier * experience / 100);
		if ( experience > _tuning.MaximumExperience )
			experience = _tuning.MaximumExperience;

		int wage = ComputeMonthlyWage(
			experience,
			_tuning.MaximumExpectedWage[role],
			_tuning.MaximumExperience );
		if ( agency.InitialWageModifier != 0 && wage != 0 )
			wage = unchecked((int)((uint)unchecked(wage * agency.InitialWageModifier) / 100u) + wage);

		int spriteVariant = (int)((random.SpriteRoll >> 2) % spriteVariantCount);
		int timeout = (int)(random.TimeoutRoll % ((uint)_tuning.StaffTimeoutTime >> 1)) +
			_tuning.StaffTimeoutTime;

		return new StaffCandidate(
			role,
			tier,
			SpriteIdForRole( role ),
			spriteVariant,
			experience,
			wage,
			timeout );
	}

	public int CountUnlockedAgencies( int promotionLevel )
	{
		int count = 0;
		while ( count < _tuning.Agencies.Count &&
			promotionLevel >= _tuning.Agencies[count].RequiredPromotionLevel )
			count++;
		if ( count == 0 )
			throw new InvalidOperationException( "Staff_InitSlot divides by zero when no agency is unlocked." );
		return count;
	}

	public static int SpriteIdForRole( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Handyman => 9,
		SimulationStaffRole.Mechanic => 10,
		SimulationStaffRole.Entertainer => 8,
		SimulationStaffRole.Guard => 11,
		SimulationStaffRole.Researcher => 12,
		SimulationStaffRole.Gardener => 18,
		_ => throw new ArgumentOutOfRangeException( nameof(role), role, null ),
	};

	public static int ComputeMonthlyWage( int experience, int maximumExpectedWage, int maximumExperience )
	{
		int wage = maximumExpectedWage;
		if ( experience <= maximumExperience )
		{
			if ( experience < 0 )
				wage = 0;
			else
			{
				wage = unchecked(((experience << 14) / maximumExperience) * maximumExpectedWage);
				wage = (wage + (wage >> 31 & 0x3fff)) >> 14;
			}
		}
		wage -= wage % 20;
		return wage < 10 ? 10 : wage;
	}
}
