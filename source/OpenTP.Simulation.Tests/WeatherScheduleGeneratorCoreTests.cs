using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherScheduleGeneratorCoreTests
{
	[Fact]
	public void NonBoundaryMonthAlwaysUsesSingleNormalWeatherRoll()
	{
		var scheduled = new WeatherMonthlyDescriptorState();
		var environment = CreateEnvironment( currentMonth: 4, gateValue: 99 );
		environment.Values[0x00a02504] = 90;
		environment.Values[0x00a02508] = 50;
		var random = new SequenceRandom( 17 );

		WeatherScheduleGeneratorCore.Call00642770( scheduled, environment, random );

		Assert.Equal( 5, scheduled.MonthIndexAt0014 );
		Assert.Equal( 0, scheduled.WeatherTypeAt0018 );
		Assert.Equal( 67, scheduled.ValueAt001c );
		Assert.Equal( 2, scheduled.DurationAt0020 );
		Assert.Equal( 1, scheduled.IsPendingAt0024 );
		Assert.Equal( 1, random.CallCount );
		Assert.Equal( new[] { 0x00a02504, 0x00a02508 }, environment.ReadAddresses );
	}

	[Theory]
	[InlineData( 0, 1, 0x00a0250c, 0x00a02510 )]
	[InlineData( 10, 2, 0x00a02520, 0x00a0251c )]
	[InlineData( 30, 3, 0x00a02528, 0x00a02524 )]
	[InlineData( 60, 4, 0x00a02518, 0x00a02514 )]
	public void BoundaryMonthWalksCumulativeChancesAndUsesTypeSpecificRange(
		int chanceRoll,
		int expectedType,
		int maximumAddress,
		int minimumAddress )
	{
		var scheduled = new WeatherMonthlyDescriptorState();
		var environment = CreateEnvironment( currentMonth: 2, gateValue: 5 );
		environment.Values[0x00a024ec] = 5;
		environment.Values[0x00a024b0] = 10;
		environment.Values[0x00a024b4] = 20;
		environment.Values[0x00a024b8] = 30;
		environment.Values[0x00a024bc] = 40;
		environment.Values[maximumAddress] = 80;
		environment.Values[minimumAddress] = 40;
		var random = new SequenceRandom( chanceRoll, 7 );

		WeatherScheduleGeneratorCore.Call00642770( scheduled, environment, random );

		Assert.Equal( 3, scheduled.MonthIndexAt0014 );
		Assert.Equal( expectedType, scheduled.WeatherTypeAt0018 );
		Assert.Equal( 47, scheduled.ValueAt001c );
		Assert.Equal( 3, scheduled.DurationAt0020 );
		Assert.Equal( 1, scheduled.IsPendingAt0024 );
		Assert.Equal( 2, random.CallCount );
	}

	[Fact]
	public void GateFailureSkipsChanceRollAndFallsBackToNormalWeather()
	{
		var scheduled = new WeatherMonthlyDescriptorState();
		var environment = CreateEnvironment( currentMonth: 2, gateValue: 4 );
		environment.Values[0x00a024ec] = 5;
		environment.Values[0x00a02504] = 30;
		environment.Values[0x00a02508] = 20;
		var random = new SequenceRandom( 6 );

		WeatherScheduleGeneratorCore.Call00642770( scheduled, environment, random );

		Assert.Equal( 0, scheduled.WeatherTypeAt0018 );
		Assert.Equal( 26, scheduled.ValueAt001c );
		Assert.Equal( 1, random.CallCount );
		Assert.Equal(
			new[] { 0x00a024ec, 0x00a02504, 0x00a02508 },
			environment.ReadAddresses );
	}

	[Fact]
	public void FailedExceptionalSelectionKeepsChanceRollThenConsumesNormalRangeRoll()
	{
		var scheduled = new WeatherMonthlyDescriptorState();
		var environment = CreateEnvironment( currentMonth: 2, gateValue: 5 );
		environment.Values[0x00a024ec] = 5;
		environment.Values[0x00a024b0] = 1;
		environment.Values[0x00a024b4] = 1;
		environment.Values[0x00a024b8] = 1;
		environment.Values[0x00a024bc] = 1;
		environment.Values[0x00a02504] = 30;
		environment.Values[0x00a02508] = 20;
		var random = new SequenceRandom( 99, 6 );

		WeatherScheduleGeneratorCore.Call00642770( scheduled, environment, random );

		Assert.Equal( 0, scheduled.WeatherTypeAt0018 );
		Assert.Equal( 26, scheduled.ValueAt001c );
		Assert.Equal( 2, random.CallCount );
	}

	[Fact]
	public void DecemberUsesTheExecutableFourthGroupIncludingGateAddressAsTypeFourChance()
	{
		var scheduled = new WeatherMonthlyDescriptorState();
		var environment = CreateEnvironment( currentMonth: 11, gateValue: 5 );
		environment.Values[0x00a024ec] = 5;
		environment.Values[0x00a024e0] = 0;
		environment.Values[0x00a024e4] = 0;
		environment.Values[0x00a024e8] = 0;
		environment.Values[0x00a02518] = 20;
		environment.Values[0x00a02514] = 10;
		var random = new SequenceRandom( 0, 3 );

		WeatherScheduleGeneratorCore.Call00642770( scheduled, environment, random );

		Assert.Equal( 4, scheduled.WeatherTypeAt0018 );
		Assert.Equal( 13, scheduled.ValueAt001c );
		Assert.Equal(
			new[]
			{
				0x00a024ec,
				0x00a024e0,
				0x00a024e4,
				0x00a024e8,
				0x00a024ec,
				0x00a02518,
				0x00a02514,
			},
			environment.ReadAddresses );
	}

	private static CapturedEnvironment CreateEnvironment( int currentMonth, int gateValue ) =>
		new( currentMonth, gateValue );

	private sealed class CapturedEnvironment : IWeatherScheduleGenerationEnvironment
	{
		private readonly int _currentMonth;
		private readonly int _gateValue;

		public CapturedEnvironment( int currentMonth, int gateValue )
		{
			_currentMonth = currentMonth;
			_gateValue = gateValue;
		}

		public Dictionary<int, int> Values { get; } = [];
		public List<int> ReadAddresses { get; } = [];

		public int GetCurrentMonthIndex006089c0() => _currentMonth;
		public int Call00608dc0() => _gateValue;

		public int ReadConfigDword( int absoluteAddress )
		{
			ReadAddresses.Add( absoluteAddress );
			return Values.GetValueOrDefault( absoluteAddress );
		}
	}

	private sealed class SequenceRandom : ICrtRandom
	{
		private readonly Queue<int> _values;

		public SequenceRandom( params int[] values ) => _values = new Queue<int>( values );

		public int CallCount { get; private set; }

		public int Next()
		{
			CallCount++;
			return _values.Dequeue();
		}
	}
}
