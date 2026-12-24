using OpenTP.Simulation.Finance;
using OpenTP.Simulation.Rides;
using OpenTP.Simulation.Timing;

/// <summary>
/// What a demolition took from one attraction. <see cref="BuiltAtTicks"/> is null when the build
/// date is unknown (restored from a save); no refund is then given.
/// </summary>
public readonly record struct DemolishedAttraction(
	TpiObjectInfo Object,
	long? BuiltAtTicks,
	bool Condemned,
	int QueueCells,
	bool ObjectRemoved );

/// <summary>
/// The park account of the running level: the Standard.sam tuning and the ported finance object
/// (Game.exe:005bfb70 to 005c1300). Rebuilt on every level load.
/// </summary>
public sealed class ParkFinance : IParkMessageReceiver, IBankAccountStatistics
{
	/// <summary>The finance object is created with the park, before anything the player places.</summary>
	public const ushort FinanceEntityId = 1;
	/// <summary>Running costs of the placed attractions, debited together after the finance close.</summary>
	public const ushort AttractionsEntityId = 2;
	public const ushort FirstStaffEntityId = 3;

	public ParkFinance( ParkEconomyTuning tuning )
	{
		Tuning = tuning;
		Account = tuning.CreateAccount( this );
	}

	public ParkEconomyTuning Tuning { get; }
	public BankAccountCore Account { get; }
	public int Balance => Account.Balance;

	/// <summary>
	/// Park turn recorded when the balance goes negative. Stays zero until the native calendar
	/// drives it.
	/// </summary>
	public int CurrentTurn { get; set; }

	// Money in and out since the last month close, and in the month before it. OpenTPI's own
	// count for the hiring window; the ParkMap statistics behind it are not ported.
	private int _monthIn, _monthOut;
	private (int In, int Out)? _lastMonth;

	/// <summary>Last month's money in and out, or this month's so far before the first close.</summary>
	public (int In, int Out) MonthFigures => _lastMonth ?? (_monthIn, _monthOut);

	void IBankAccountStatistics.AddIncome( int amount ) => _monthIn = unchecked(_monthIn + amount);
	void IBankAccountStatistics.AddExpenditure( int amount ) => _monthOut = unchecked(_monthOut + amount);
	void IBankAccountStatistics.AddAdmissionTakings( int amount ) { }
	void IBankAccountStatistics.RecordAdmissionPayment( int amount ) { }

	/// <summary>ParkMap statistic +0x20f28: running costs debited since the park opened.</summary>
	public RideMonthlyParkStatisticsState RunningCosts { get; } = new();

	/// <summary>Raised once, when a month close finds the park bankrupt (message 0x13, subtype 2).</summary>
	public event System.Action? WentBankrupt;

	private bool _bankrupt;

	ushort IParkMessageReceiver.EntityId => FinanceEntityId;

	/// <summary>
	/// Finance_ReceiveMessage (005c08e0): the month close (005c0b10) pays the loan instalments
	/// and tests the overdraft, the year change (005c0a36) restarts the yearly profit.
	/// </summary>
	void IParkMessageReceiver.ReceiveParkMessage( int messageCode, GameTimeCalendarFields date )
	{
		if ( messageCode == 0x0c )
		{
			Account.CloseAccountingPeriod( CurrentTurn );
			_lastMonth = (_monthIn, _monthOut);
			_monthIn = _monthOut = 0;
			// A lost park (mode 4) ignores the message from then on.
			if ( !_bankrupt && BankruptcyCore.IsBankrupt( Balance, Account.LastBalance, Account.TurnEnteredRed,
					 (uint)CurrentTurn, (int)GameTimeFunnyClockCore.DefaultFunnySecondsPerRealSecond ) )
			{
				_bankrupt = true;
				WentBankrupt?.Invoke();
			}
		}
		else if ( messageCode == 0x0d )
			Account.ResetYearlyProfit();
	}

	/// <summary>Finance_Withdraw (005c07b0): no affordability test, callers check first.</summary>
	public void Withdraw( int amount ) => Account.Withdraw( amount, CurrentTurn );

	/// <summary>Finance_AddIncome (005c0760).</summary>
	public void AddIncome( int amount ) => Account.AddIncome( amount );

	public bool CanAfford( int cost ) => ConstructionCostCore.CanAfford( Balance, cost );

	/// <summary>The catalogue price, Upgrades[0].CostOfUpgrade (005cfeb0).</summary>
	public static int CataloguePrice( TpiObjectInfo info )
		=> info.Upgrades.Length > 0 ? info.Upgrades[0].CostOfUpgrade : 0;

	/// <summary>ParkObject_ConstructType3 (005db1b0).</summary>
	public void PayObject( TpiObjectInfo info )
	{
		int charge = ConstructionCostCore.ObjectCharge( info.IsSpecial, info.IsObstacle, CataloguePrice( info ) );
		if ( charge != 0 )
			Withdraw( charge );
	}

	/// <summary>Tile_SetType (0067cb70): one withdrawal per new tile.</summary>
	public void PayTiles( int count, int costPerTile )
	{
		for ( int i = 0; i < count; i++ )
			Withdraw( costPerTile );
	}

	/// <summary>What demolishing an object of this age would give back for it (005de780).</summary>
	public int ScrapValue( TpiObjectInfo info, long ageTicks, bool condemned )
	{
		if ( info.Upgrades.Length == 0 )
			return 0;
		var scrap = info.Upgrades[0].ScrapValueByYear;
		int rate = ConstructionCostCore.RefundRate( condemned, ageTicks, 0, scrap, scrap[0] );
		return ConstructionCostCore.Refund( rate, CataloguePrice( info ) );
	}

	/// <summary>
	/// Removed queue tiles (0067fde0), the object's resale (005de780) and, for a whole ride, the
	/// deduction of the free entrance tile (00666da0). Paths give nothing back.
	/// </summary>
	public void RefundDemolition( DemolishedAttraction removed, long nowTicks )
	{
		var info = removed.Object;
		// Watered objects take their rate from their script, which is not ported.
		if ( removed.BuiltAtTicks is not { } built || info.Upgrades.Length == 0 || info.Usage.RequiresWatering )
			return;

		// Placed objects stay at level 0 (upgrades need mechanics) and record no visitor use.
		var scrap = info.Upgrades[0].ScrapValueByYear;
		int rate = ConstructionCostCore.RefundRate( removed.Condemned, nowTicks - built, 0, scrap, scrap[0] );
		int queueCell = ConstructionCostCore.Refund( rate, Tuning.Costs.QueueCell );
		for ( int i = 0; i < removed.QueueCells; i++ )
			AddIncome( queueCell );

		if ( !removed.ObjectRemoved )
			return;
		AddIncome( ConstructionCostCore.Refund( rate, CataloguePrice( info ) ) );
		if ( info.HasQueue && removed.QueueCells > 0 )
			Withdraw( queueCell );
	}
}
