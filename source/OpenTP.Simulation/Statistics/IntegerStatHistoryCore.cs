namespace OpenTP.Simulation.Statistics;

/// <summary>
/// Integer circular-history layout used by Theme Park Inc statistics objects.
/// The append/lookup state transitions are shared by the executable helpers at
/// 005ba700, 005eb090, and 005eb320.
/// </summary>
public class IntegerStatHistoryCore
{
	private readonly int[] _data;

	public IntegerStatHistoryCore( int entryCount )
	{
		if ( entryCount <= 0 )
			throw new ArgumentOutOfRangeException( nameof(entryCount) );

		_data = new int[entryCount];
	}

	public int EntryCount => _data.Length;
	public int CurrentValue { get; set; }
	public int CurrentEntry { get; private set; } = -1;
	public byte WrappedAround { get; private set; }
	public IReadOnlyList<int> Data => _data;

	/// <summary>Relative lookup control flow from 005eb090.</summary>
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

	/// <summary>Bit-identical index/wrap mutation from 005ba700/005eb320.</summary>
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

	/// <summary>
	/// FUN_005bc4a0: sum at most <paramref name="maximumEntries"/> recent
	/// signed DWORD entries, storing the x87 result back to double each pass.
	/// Returns the clamped entry count left in EAX by the original function.
	/// </summary>
	public int SumRecent( int maximumEntries, out double sum )
	{
		int available = WrappedAround == 0 ? unchecked(CurrentEntry + 1) : EntryCount;
		int count = maximumEntries <= available ? maximumEntries : available;
		sum = 0.0;

		for ( int relativeIndex = 0; relativeIndex < count; relativeIndex++ )
		{
			if ( relativeIndex >= EntryCount )
				continue;

			int entry = CurrentEntry;
			if ( entry < relativeIndex )
			{
				if ( WrappedAround == 0 )
					continue;
				entry = unchecked(entry - relativeIndex + EntryCount);
			}
			else
			{
				entry -= relativeIndex;
			}

			sum = (double)_data[entry] + sum;
		}

		return count;
	}

	public void AppendCurrentThenClear()
	{
		Append( CurrentValue );
		CurrentValue = 0;
	}
}

/// <summary>The 0x250-byte, 144-DWORD history used by ride and park statistics.</summary>
public sealed class StatHistory144Core : IntegerStatHistoryCore
{
	public const int Capacity = 0x90;

	public StatHistory144Core()
		: base( Capacity )
	{
	}
}

/// <summary>The 144-entry float ring written at ParkMap +0x21ab8.</summary>
public sealed class FloatStatHistory144Core
{
	private readonly float[] _data = new float[StatHistory144Core.Capacity];

	public int CurrentEntry { get; private set; } = -1;
	public byte WrappedAround { get; private set; }
	public IReadOnlyList<float> Data => _data;

	public void Append( float value )
	{
		int nextEntry = unchecked(CurrentEntry + 1);
		CurrentEntry = nextEntry;
		if ( StatHistory144Core.Capacity <= nextEntry )
		{
			CurrentEntry = 0;
			WrappedAround = 1;
		}

		_data[CurrentEntry] = value;
	}
}
