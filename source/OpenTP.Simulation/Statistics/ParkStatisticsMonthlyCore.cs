namespace OpenTP.Simulation.Statistics;

/// <summary>
/// ParkMap statistics fields consumed by ParkStatistics_RollMonthly. Unknown
/// statistic meanings deliberately retain their executable offsets.
/// </summary>
public sealed class ParkMonthlyStatisticsState
{
	public StatHistory144Core HistoryAt1f118 { get; } = new();
	public StatHistory144Core HistoryAt1f368 { get; } = new();
	public StatHistory144Core HistoryAt1f5b8 { get; } = new();
	public StatHistory144Core HistoryAt1f808 { get; } = new();
	public StatHistory144Core HistoryAt1fa58 { get; } = new();
	public StatHistory144Core HistoryAt1fca8 { get; } = new();
	public StatHistory144Core HistoryAt1fef8 { get; } = new();
	public StatHistory144Core HistoryAt20148 { get; } = new();
	public StatHistory144Core HistoryAt20398 { get; } = new();
	public StatHistory144Core HistoryAt205e8 { get; } = new();
	public StatHistory144Core HistoryAt20838 { get; } = new();
	public StatHistory144Core HistoryAt20a88 { get; } = new();
	public StatHistory144Core HistoryAt20cd8 { get; } = new();
	public StatHistory144Core HistoryAt20f28 { get; } = new();
	public StatHistory144Core HistoryAt21178 { get; } = new();
	public StatHistory144Core HistoryAt213c8 { get; } = new();
	public StatHistory144Core HistoryAt21618 { get; } = new();
	public StatHistory144Core HistoryAt21868 { get; } = new();
	public FloatStatHistory144Core HistoryAt21ab8 { get; } = new();
	public StatHistory144Core HistoryAt21d08 { get; } = new();
	public StatHistory144Core HistoryAt21f58 { get; } = new();

	// This source history has 50 DWORD entries: data +0x04, index +0xcc,
	// count +0xd0, and wrap byte +0xd4 (005bc4a0).
	public IntegerStatHistoryCore HistoryAt221a8 { get; } = new( 0x32 );

	public int CounterAt22824 { get; set; }
	public int CounterAt22828 { get; set; }
	public int CounterAt22834 { get; set; }
}

/// <summary>
/// Producers whose bodies are separate from the confirmed rollover function.
/// Address names prevent unproven gameplay meanings from entering the port.
/// </summary>
public interface IParkStatisticsMonthlyEnvironment
{
	int ReadScalarValueAtAa012c();
	int FinanceGetBalance();
	int Call005b0210( int argument );
	int Call005b02e0( int argument );
	float Call005af940( int argument );
	int Call005affb0( int argument );
	int DivideWithX87AndConvertToInt32( double dividend, int divisor );
	int Call005b81f0();
}

/// <summary>
/// Exact message-0x0c rollover at Game.exe:005af220-005af634. Producer
/// functions remain explicit dependencies until their own ports are proven.
/// </summary>
public static class ParkStatisticsMonthlyCore
{
	public static void ProcessMonthChanged(
		ParkMonthlyStatisticsState statistics,
		IParkStatisticsMonthlyEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( statistics );
		ArgumentNullException.ThrowIfNull( environment );

		statistics.HistoryAt1f5b8.Append( environment.ReadScalarValueAtAa012c() );
		statistics.HistoryAt1f118.Append( environment.FinanceGetBalance() );

		statistics.HistoryAt1f808.AppendCurrentThenClear();
		statistics.HistoryAt1fa58.AppendCurrentThenClear();
		statistics.HistoryAt1fca8.AppendCurrentThenClear();
		statistics.HistoryAt1fef8.AppendCurrentThenClear();
		statistics.HistoryAt20148.AppendCurrentThenClear();
		statistics.HistoryAt20398.AppendCurrentThenClear();
		statistics.HistoryAt205e8.AppendCurrentThenClear();
		statistics.HistoryAt20838.AppendCurrentThenClear();
		statistics.HistoryAt20a88.AppendCurrentThenClear();
		statistics.HistoryAt20cd8.AppendCurrentThenClear();
		statistics.HistoryAt20f28.AppendCurrentThenClear();
		statistics.HistoryAt21868.AppendCurrentThenClear();

		statistics.HistoryAt21178.Append( environment.Call005b0210( 0 ) );
		statistics.HistoryAt213c8.Append( statistics.CounterAt22834 );
		statistics.HistoryAt21618.Append( environment.Call005b02e0( 0 ) );
		statistics.HistoryAt21ab8.Append( environment.Call005af940( 0 ) );
		statistics.HistoryAt1f368.Append( environment.Call005affb0( 0 ) );

		statistics.CounterAt22824 = 0;
		statistics.CounterAt22828 = 0;
		statistics.CounterAt22834 = 0;

		int count = statistics.HistoryAt221a8.SumRecent( 0x32, out double sum );
		int average = count <= 0
			? 0
			: environment.DivideWithX87AndConvertToInt32( sum, count );
		statistics.HistoryAt21d08.Append( average );

		statistics.HistoryAt21f58.Append( environment.Call005b81f0() );
	}
}
