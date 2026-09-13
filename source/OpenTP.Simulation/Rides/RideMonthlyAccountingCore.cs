namespace OpenTP.Simulation.Rides;

/// <summary>
/// The 0x250-byte integer history used by the six long ride-statistics series.
/// RideStatistics_Construct (Game.exe:005e9dc0) initializes 144 entries, index
/// -1, and a cleared wrap byte. The append and lookup operations are at
/// 005eb320 and 005eb090 respectively.
/// </summary>
public sealed class RideStatHistory144Core
{
	public const int EntryCount = 0x90;

	private readonly int[] _data = new int[EntryCount];

	public int CurrentValue { get; set; }
	public int CurrentEntry { get; private set; } = -1;
	public byte WrappedAround { get; private set; }
	public IReadOnlyList<int> Data => _data;

	/// <summary>UnsignedStatHistory144_TryGetRelative (005eb090).</summary>
	public bool TryGetRelative( int relativeIndex, out int value )
	{
		if ( relativeIndex < EntryCount )
		{
			int currentEntry = CurrentEntry;
			if ( relativeIndex <= currentEntry )
			{
				value = _data[currentEntry - relativeIndex];
				return true;
			}

			if ( WrappedAround != 0 )
			{
				value = _data[unchecked(currentEntry - relativeIndex + EntryCount)];
				return true;
			}
		}

		value = 0;
		return false;
	}

	/// <summary>
	/// Bit-identical state mutation shared by UnsignedStatHistory144_Append
	/// (005eb320) and SignedStatHistory144_Append (005ba700).
	/// </summary>
	public void Append( int value )
	{
		int nextEntry = unchecked(CurrentEntry + 1);
		CurrentEntry = nextEntry;
		if ( EntryCount <= nextEntry )
		{
			CurrentEntry = 0;
			WrappedAround = 1;
		}

		_data[CurrentEntry] = value;
	}
}

/// <summary>
/// The six 0x250-byte histories at offsets +0x6e8 through +0x14c7 of the
/// 0x14c8-byte object built by RideStatistics_Construct. Semantics not proven
/// independently of Ride_ReceiveMessage retain their offsets as names.
/// </summary>
public sealed class RideMonthlyStatisticsState
{
	public RideStatHistory144Core StatAt006e8 { get; } = new();
	public RideStatHistory144Core StatAt00938 { get; } = new();
	public RideStatHistory144Core StatAt00b88 { get; } = new();
	public RideStatHistory144Core StatAt00dd8 { get; } = new();
	public RideStatHistory144Core StatAt01028 { get; } = new();
	public RideStatHistory144Core StatAt01278 { get; } = new();
}

/// <summary>Type-3 ride/stall fields read or written by message 0x0c.</summary>
public sealed class RideMonthlyAccountingState
{
	public int RunningCostAt0084 { get; set; }
	public int OperationalStateAt00a0 { get; set; }
	public byte BeenAroundAtLeastAMonthAt0040 { get; set; }
	public RideMonthlyStatisticsState? StatisticsAt0130 { get; set; }
}

/// <summary>ParkMap statistic updated at +0x20f28 after the withdrawal.</summary>
public sealed class RideMonthlyParkStatisticsState
{
	public int TotalRideCostsAt20f28 { get; set; }
}

public interface IRideMonthlyAccountingEnvironment
{
	void Call0064ebe0( int amount );
	void FinanceWithdraw( int amount );
}

/// <summary>
/// Exact message-0x0c branch of Ride_ReceiveMessage
/// (Game.exe:005defff-005df19c). This processes one entity; message-bus
/// traversal remains outside until every monthly receiver is ported.
/// </summary>
public static class RideMonthlyAccountingCore
{
	public static void ProcessMonthChanged(
		RideMonthlyAccountingState ride,
		RideMonthlyParkStatisticsState parkStatistics,
		IRideMonthlyAccountingEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( ride );
		ArgumentNullException.ThrowIfNull( parkStatistics );
		ArgumentNullException.ThrowIfNull( environment );

		int runningCost = ride.OperationalStateAt00a0 is 1 or 4
			? 0
			: ride.RunningCostAt0084;

		int priorStatAt00938 = 0;
		RideMonthlyStatisticsState? statistics = ride.StatisticsAt0130;
		if ( statistics is not null )
			statistics.StatAt00938.TryGetRelative( 0, out priorStatAt00938 );

		int amount = unchecked(runningCost + priorStatAt00938);
		ride.BeenAroundAtLeastAMonthAt0040 = 1;

		if ( statistics is not null )
		{
			statistics.StatAt00dd8.CurrentValue = runningCost;
			statistics.StatAt00b88.CurrentValue = unchecked(
				statistics.StatAt00dd8.CurrentValue + statistics.StatAt00938.CurrentValue);
			statistics.StatAt01028.CurrentValue = unchecked(
				statistics.StatAt006e8.CurrentValue - statistics.StatAt00b88.CurrentValue);

			AppendCurrentThenClear( statistics.StatAt006e8 );
			AppendCurrentThenClear( statistics.StatAt00938 );
			AppendCurrentThenClear( statistics.StatAt00dd8 );
			AppendCurrentThenClear( statistics.StatAt01278 );
			AppendCurrentThenClear( statistics.StatAt00b88 );
			AppendCurrentThenClear( statistics.StatAt01028 );
		}

		environment.Call0064ebe0( amount );
		environment.FinanceWithdraw( amount );
		parkStatistics.TotalRideCostsAt20f28 = unchecked(
			parkStatistics.TotalRideCostsAt20f28 + amount);
	}

	private static void AppendCurrentThenClear( RideStatHistory144Core history )
	{
		history.Append( history.CurrentValue );
		history.CurrentValue = 0;
	}
}
