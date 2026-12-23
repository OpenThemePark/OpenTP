namespace OpenTP.Simulation.Finance;

/// <summary>One LoanInfo[n] entry of Standard.sam.</summary>
public sealed record LoanOffer( int Amount, int AprPercent, int RepaymentPeriod, int LenderNameIndex );

/// <summary>
/// The Costs.* values of Standard.sam. MapCell, KartTrackCell and WaterTrackCell are read but
/// their native consumers (land purchase, track laying) are not connected yet.
/// </summary>
public sealed record ConstructionCosts( int PathCell, int QueueCell, int MapCell, int KartTrackCell, int WaterTrackCell );

/// <summary>
/// The Standard.sam values copied into the finance object by AdmissionFee_Init
/// (Game.exe:005bfb70) and read by the construction functions.
/// </summary>
public sealed record ParkEconomyTuning(
	int InitialCash,
	int InitialAdmissionFee,
	IReadOnlyList<LoanOffer> Loans,
	ConstructionCosts Costs )
{
	/// <summary>A new park account, initialised as AdmissionFee_Init does.</summary>
	public BankAccountCore CreateAccount( IBankAccountStatistics? statistics = null )
		=> new( InitialCash, InitialAdmissionFee, Loans.Select( CreateLoan ), statistics );

	/// <summary>
	/// One loan slot of 005bfb70. The "available" flag is the unsigned test amount &lt; 0x2711;
	/// later unlocks are not ported.
	/// </summary>
	public static LoanState CreateLoan( LoanOffer offer ) => new()
	{
		Available = (uint)offer.Amount < 0x2711 ? 1 : 0,
		Amount = offer.Amount,
		AprPercent = offer.AprPercent,
		RepaymentPeriod = offer.RepaymentPeriod,
		MonthlyRepayment = MonthlyRepayment( offer ),
		LenderNameIndex = offer.LenderNameIndex,
	};

	/// <summary>
	/// __ftol( amount * pow( 1 + apr * 0.01, period * (1/12) * 0.5 ) / period ), with the
	/// doubles at 0093ddf8, 0093b858, 0093dde8 and 0093abd0. A zero period makes the x87 store
	/// an integer indefinite whose low 32 bits are zero.
	/// </summary>
	public static int MonthlyRepayment( LoanOffer offer )
	{
		if ( offer.RepaymentPeriod == 0 )
			return 0;
		double factor = Math.Pow( 1.0 + offer.AprPercent * 0.01, offer.RepaymentPeriod * (1.0 / 12.0) * 0.5 );
		return unchecked((int)(long)(offer.Amount * factor / offer.RepaymentPeriod));
	}
}
