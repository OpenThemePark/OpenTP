namespace OpenTP.Simulation.Staff;

/// <summary>Inc 00a02254/58/5c and 00a02294/98/9c, from AllStaffConstants.</summary>
public sealed record StaffRestTuning( int Level, int NoRoom, int Inaccessible,
	int SlackingEnergy, int SlackingDistance, int Capacity );

/// <summary>Inc AllStaffConstants, 00a02264/68/70/74/78/7c.</summary>
public sealed record StaffMotivationTuning( int UnHappyWageVal, int HappyWageVal,
	float MinHappinessRecuperationRate, float MaxHappinessRecuperationRate,
	float MinRecuperationRate, float MaxRecuperationRate )
{
	public StaffRestTuning? Rest { get; init; }
}

/// <summary>
/// Inc staff +0x234, shared between payroll and the walking employee.
/// +0x230 (happiness), +0x238 (energy) and the strike scheduler are separate.
/// </summary>
public sealed class StaffMotivation
{
	// Both constructors finish at 00626390, including the 006263e1 store.
	public float Value { get; private set; } = 100f;

	/// <summary>Shared by the roster and walker. Null on World and on legacy saves without either reading.</summary>
	public StaffCondition? Condition { get; set; }

	/// <summary>006268db converts to an unsigned byte and writes a float. 0062747e loads that float.</summary>
	public float Capture() => (byte)Value;

	public void Restore( float value )
	{
		if ( !float.IsFinite( value ) || value is < 0f or > 100f )
			throw new InvalidDataException( "Invalid staff motivation." );
		Value = value;
	}

	/// <summary>0062aae0, reached only on the last increment of training.</summary>
	public void CompleteTraining() => Value = 100f;

	/// <summary>0062cda0, type 4 via 0062cdd8 and 0062ce17. Called after the 0x0c withdrawal.</summary>
	public void ApplyMechanicSalary( StaffCandidateTuning settings, int tier, int experience, int wage )
		=> ApplySalary( settings, SimulationStaffRole.Mechanic, tier, experience, wage );

	/// <summary>0062cdad..0062ce35 chooses MaxWage by employee type for all six jobs.</summary>
	public void ApplySalary( StaffCandidateTuning settings, SimulationStaffRole role, int tier, int experience, int wage )
	{
		if ( settings.Motivation is not { } rates ) return; // World has no Inc agency effects.
		var agency = settings.Agencies[tier];
		// 0062ce35..0062ce90: the hiring calculation uses a percentage, this one adds a flat amount.
		int target = StaffCandidateGenerator.ComputeMonthlyWage( experience,
			settings.MaximumExpectedWage[role], settings.MaximumExperience )
			+ agency.InitialWageModifier;
		// 0062ceb7 halves the signed loss before converting to float.
		int amount = wage < target
			? rates.UnHappyWageVal * (1 + agency.MotivationLossModifier)
			: rates.HappyWageVal * (1 + agency.MotivationGainModifier);
		Value = Math.Clamp( Value + (wage < target ? -(amount / 2) : amount), 0f, 100f );
		// 0062cf05..0f multiplies by -0.25f before adding. 0062cfdc adds the full gain.
		Condition?.ChangeHappiness( wage < target ? amount * -.25 : amount );
	}

	/// <summary>
	/// 0062a1c0, one tick of state 3. Do not apply to ordinary idle staff.
	/// The caller tests the updated energy at 0062a33e.
	/// </summary>
	public void RecoverAtRest( StaffCandidateTuning settings, int tier, int experience )
	{
		if ( settings.Motivation is not { } rates ) return;
		// 0062a23b..0062a285 keeps the rate in the FPU until the +0x234 store at 0062a338.
		double rate = (uint)experience / (double)settings.MaximumExperience * 10 * rates.MinHappinessRecuperationRate;
		rate += settings.Agencies[tier].HappinessRecuperationModifier * rate * 0.01f;
		rate = Math.Min( rate, rates.MaxHappinessRecuperationRate );
		Condition?.Rest( rates, settings.Agencies[tier], experience, rate );
		Value = (float)Math.Clamp( Value + rate, 0, 100 );
	}
}
