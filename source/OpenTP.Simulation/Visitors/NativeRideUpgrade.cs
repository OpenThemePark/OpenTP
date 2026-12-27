namespace OpenTP.Simulation.Visitors;

/// <summary>
/// Inc, one placed attraction. Level is mUpgradeLevel (+64h), Requested is the
/// upgrade branch of operational state +a0h == 2. A new ride starts at default.
/// The catalogue's researched level and the mechanic's timer live elsewhere.
/// </summary>
public readonly record struct NativeRideUpgrade( byte Level, bool Requested )
{
	/// <summary>Upgrades[n], a 0x48-byte stride. Include the base entry at index zero.</summary>
	public readonly record struct Tier( int CostOfUpgrade, int DurationOfUpgrade,
		int InitSpeed, int InitCapacity, int InitDuration );

	public readonly record struct Limits( int MinCapacity, int MaxCapacity, int MinDuration, int MaxDuration );

	/// <summary>
	/// Effects for the caller to apply once. Null settings mean no corresponding write.
	/// Preserve the ride's life. Release the mechanic, clear wear and request reopening
	/// through the park's normal track and weather checks (005e2c2e..005e2fba).
	/// </summary>
	public readonly record struct Completion( NativeRideUpgrade State, int Cost, int? Speed, int? Capacity, int? Duration )
	{
		public float Condition => 100f;
	}

	/// <summary>
	/// 00594ebe..00594fde. The UI offers just the next level. The catalogue DWORD
	/// at +14h starts at zero (005cff4e) and is set by completed research (00620062).
	/// The caller checks whether the upgrade menu itself is available.
	/// </summary>
	public int? Offer( int researchedLevel )
		=> !Requested && Level < 2 && Level + 1 <= researchedLevel ? -( Level + 1 ) : null;

	/// <summary>
	/// 00595183..005951b6 and 005e3639..005e3659. Only a strictly greater signed
	/// balance is admitted. +42h bit 4 comes from Info.IsChoosable (005db6ee).
	/// A successful request closes the ride for work. No funds move until completion.
	/// </summary>
	public NativeRideUpgrade Request( int command, int researchedLevel, bool isChoosable,
		int balance, IReadOnlyList<Tier> tiers )
	{
		if ( command != Offer( researchedLevel ) || !isChoosable || balance <= Next( tiers ).CostOfUpgrade )
			return this;
		return this with { Requested = true };
	}

	/// <summary>005e36a0..005e36f5. Withdraw the pending request without changing the level.</summary>
	public NativeRideUpgrade Cancel() => this with { Requested = false };

	/// <summary>
	/// 0062e4c0, type 4 → 0062e54e. Inc Standard.sam: MotivationFactor 25,
	/// Mechanic.MinWorkDuration 80, MaxWorkDuration 20. Both divisions truncate.
	/// </summary>
	public static int MechanicFactor( int experience, int wage, float motivation )
	{
		unchecked
		{
			if ( (uint)wage < 10 ) return 200;
			int effective = Math.Max( 1, experience - (100 - (byte)(int)motivation) * 25 );
			if ( effective > NativeVisitors.MaxExperience ) return 20;
			int fraction = (effective << 14) / NativeVisitors.MaxExperience;
			return 80 - fraction * (80 - 20) / 0x4000;
		}
	}

	/// <summary>
	/// On entering mechanic state 0x16 (005da175..005da1d3), calculate once.
	/// +2f8h + 72*current = DurationOfUpgrade of the next level.
	/// </summary>
	public int WorkTurns( IReadOnlyList<Tier> tiers, int experience, int wage, float motivation )
	{
		if ( !Requested ) throw new InvalidOperationException( "No pending ride upgrade." );
		return unchecked( Next( tiers ).DurationOfUpgrade * MechanicFactor( experience, wage, motivation ) );
	}

	/// <summary>World 004da3e8..004da418. The next tier uses the mechanic's grade table.</summary>
	public int WorldWorkTurns( IReadOnlyList<Tier> tiers, int workDuration )
	{
		if ( !Requested ) throw new InvalidOperationException( "No pending ride upgrade." );
		return unchecked( Next( tiers ).DurationOfUpgrade * workDuration );
	}

	/// <summary>
	/// 005da7dd..005da845. Nonzero on entry consumes this turn, even when it
	/// becomes zero. True means the mechanic can finish the upgrade on this turn.
	/// </summary>
	public static bool WorkTurn( ref int timer )
	{
		if ( timer == 0 ) return true;
		timer = unchecked( timer - 1 );
		return false;
	}

	/// <summary>
	/// 005e2910..005e2c00. The mechanic has finished. Only state 2 advances the
	/// level and calls Finance_Withdraw. There is no second affordability check.
	/// Use the returned State before dispatching more work. For other states the
	/// caller retains the ordinary repair path.
	/// </summary>
	public Completion? Finish( IReadOnlyList<Tier> tiers, Limits limits )
	{
		if ( !Requested ) return null;
		var tier = Next( tiers );
		var settings = InitialSettings( tier, limits );
		return new Completion( new NativeRideUpgrade( (byte)(Level + 1), false ), tier.CostOfUpgrade,
			settings.Speed, settings.Capacity, settings.Duration );
	}

	// 005db892..005db9b9 on purchase and 005e2910..005e2c00 after an upgrade.
	// Each nonpositive setting leaves its own field untouched.
	public static (int? Speed, int? Capacity, int? Duration) InitialSettings( Tier tier, Limits limits )
		=> (tier.InitSpeed > 0 ? tier.InitSpeed : null,
			tier.InitCapacity > 0 ? Setting( tier.InitCapacity, limits.MinCapacity, limits.MaxCapacity, true ) : null,
			tier.InitDuration > 0 ? Setting( tier.InitDuration, limits.MinDuration, limits.MaxDuration, false ) : null);

	// 005dfb48..005dfbf9 bypasses the capacity bounds if their sum is nonpositive.
	// 005e2b1a..005e2baa always bounds duration. Compare after narrowing to AL.
	private static int Setting( int initial, int min, int max, bool capacity )
	{
		int value = unchecked( (byte)initial );
		if ( capacity && unchecked( min + max ) <= 0 ) return value;
		return unchecked( (byte)(value < min ? min : value > max ? max : value) );
	}

	private Tier Next( IReadOnlyList<Tier> tiers )
	{
		ArgumentNullException.ThrowIfNull( tiers );
		if ( Level >= 2 || Level + 1 >= tiers.Count )
			throw new InvalidDataException( "Missing or out-of-range ride upgrade level." );
		return tiers[Level + 1];
	}
}
