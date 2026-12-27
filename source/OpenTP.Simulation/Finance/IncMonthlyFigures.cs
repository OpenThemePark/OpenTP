namespace OpenTP.Simulation.Finance;

/// <summary>Inc 005af2a9..005af396. Retain the single closed month read by 005b9880 and 005c4e55.</summary>
public sealed class IncMonthlyFigures
{
	public readonly record struct Month( int Income, int Spending, int Takings )
	{
		// 005c4f58..65 subtracts the two signed totals in x87 before conversion.
		public int Net => (long)Income - Spending is >= int.MinValue and <= int.MaxValue
			? unchecked(Income - Spending) : int.MinValue;
	}

	public Month Current { get; private set; }
	public Month? Closed { get; private set; }
	public bool Partial { get; private set; }

	// The bank reports loans and redemptions too. Only sales (005e5e45) and
	// admissions (005c0e5b) contribute to the five counters summed by 005b9880.
	public void Income( int amount ) => Current = Current with { Income = unchecked(Current.Income + amount) };
	public void Spend( int amount ) => Current = Current with { Spending = unchecked(Current.Spending + amount) };
	public void Take( int amount ) => Current = Current with { Takings = unchecked(Current.Takings + amount) };

	public void Close()
	{
		Closed = Partial ? null : Current;
		Current = default;
		Partial = false;
	}

	public void Restore( Month current, Month? closed, bool partial )
	{
		Current = current;
		Closed = partial ? null : closed;
		Partial = partial;
	}
}
