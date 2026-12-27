namespace OpenTP.Simulation.Staff;

/// <summary>Inc staff +0x230 and +0x238, distinct from +0x234. Measurements are unavailable on World.</summary>
public sealed class StaffCondition
{
	private readonly int _maximumExperience;
	public float Happiness { get; private set; }
	public float Energy { get; private set; }

	// 0062686e, 00626c4f and 005aff27 truncate the live values to unsigned bytes.
	public byte HappinessPercent => (byte)Happiness;
	public byte EnergyPercent => (byte)Energy;

	private StaffCondition( StaffCandidateTuning settings, float happiness, float energy )
	{
		if ( settings.Motivation == null || settings.MaximumExperience <= 0 ||
			!float.IsFinite( happiness ) || happiness is < 0 or > 100 ||
			!float.IsFinite( energy ) || energy is < 0 or > 100 )
			throw new InvalidDataException( "Invalid Inc employee condition." );
		_maximumExperience = settings.MaximumExperience;
		(Happiness, Energy) = (happiness, energy);
	}

	/// <summary>006263d6..006263ec, only for a newly hired employee.</summary>
	public static StaffCondition? Hire( StaffCandidateTuning settings )
		=> settings.Motivation == null ? null : new StaffCondition( settings, 100, 100 );

	public static StaffCondition? Restore( StaffCandidateTuning settings, float? happiness, float? energy )
	{
		if ( happiness == null && energy == null ) return null;
		if ( happiness is not { } h || energy is not { } e )
			throw new InvalidDataException( "Incomplete employee condition." );
		return new StaffCondition( settings, h, e );
	}

	internal void ChangeHappiness( double delta ) => Happiness = (float)Math.Clamp( Happiness + delta, 0, 100 );

	/// <summary>0062b3e0 / 0062b4d0. State 24 at 006289bd stores the factor and energy delta as singles.</summary>
	public void Exert( int experience, bool researching = false )
	{
		double factor = 1 - (uint)experience / (double)_maximumExperience;
		if ( researching ) factor = (float)factor;
		double loss = factor * .1f;
		if ( researching ) loss = (float)loss;
		Energy = (float)Math.Clamp( Energy - loss, 0, 100 );
		ChangeHappiness( factor * -.05f );
	}

	// 0062a1dc..0062a304. State 3 only. The room dispatch is a separate action.
	internal void Rest( StaffMotivationTuning rates, StaffAgencyTier agency, int experience, double happiness )
	{
		double gain = rates.MinRecuperationRate + (uint)experience / (double)_maximumExperience;
		gain += agency.RecuperationModifier * gain * .01f;
		Energy = Math.Clamp( Energy + (float)Math.Min( gain, rates.MaxRecuperationRate ), 0f, 100f );
		ChangeHappiness( happiness );
	}
}
