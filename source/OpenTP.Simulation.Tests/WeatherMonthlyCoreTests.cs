using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherMonthlyCoreTests
{
	[Fact]
	public void DuePendingWeatherIsAppliedClearedAndBroadcastBeforeEndMonthCheck()
	{
		var state = new WeatherMonthlyState();
		state.Scheduled.MonthIndexAt0014 = 12;
		state.Scheduled.WeatherTypeAt0018 = 2;
		state.Scheduled.ValueAt001c = 70;
		state.Scheduled.DurationAt0020 = 3;
		state.Scheduled.IsPendingAt0024 = 1;
		var environment = new CapturedEnvironment( currentMonthIndex: 12 );

		WeatherMonthlyCore.ReceiveMessage( 0x0c, state, environment );

		Assert.Equal( 0, state.Scheduled.IsPendingAt0024 );
		Assert.Equal(
			new[] { "month", "apply", "broadcast:70:3:2" },
			environment.Calls );
	}

	[Theory]
	[InlineData( 1, 0x154 )]
	[InlineData( 2, 0x157 )]
	[InlineData( 3, 0x15b )]
	[InlineData( 4, 0x15a )]
	public void ExpiredCurrentWeatherGeneratesAndQueuesTypeSpecificAdvice(
		int generatedType,
		int expectedResponse )
	{
		var state = new WeatherMonthlyState
		{
			CurrentMonthIndexAt0028 = 1,
			CurrentDurationAt0034 = 1,
		};
		var environment = new CapturedEnvironment( currentMonthIndex: 4, generatedType );

		WeatherMonthlyCore.ReceiveMessage( 0x0c, state, environment );

		Assert.Equal( new[] { "month", "generate", $"advisor:{expectedResponse}" }, environment.Calls );
	}

	[Fact]
	public void FuturePendingWeatherAndOtherMessagesHaveNoSideEffects()
	{
		var state = new WeatherMonthlyState();
		state.Scheduled.MonthIndexAt0014 = 8;
		state.Scheduled.IsPendingAt0024 = 1;
		var environment = new CapturedEnvironment( currentMonthIndex: 7 );

		WeatherMonthlyCore.ReceiveMessage( 0x0b, state, environment );
		WeatherMonthlyCore.ReceiveMessage( 0x0c, state, environment );

		Assert.Equal( new[] { "month" }, environment.Calls );
	}

	private sealed class CapturedEnvironment : IWeatherMonthlyEnvironment
	{
		private readonly int _currentMonthIndex;
		private readonly int _generatedType;

		public CapturedEnvironment( int currentMonthIndex, int generatedType = 0 )
		{
			_currentMonthIndex = currentMonthIndex;
			_generatedType = generatedType;
		}

		public List<string> Calls { get; } = [];

		public int GetCurrentMonthIndex006089c0() { Calls.Add( "month" ); return _currentMonthIndex; }

		public void Call00642a80( WeatherMonthlyState state )
		{
			Calls.Add( "apply" );
			state.CurrentMonthIndexAt0028 = state.Scheduled.MonthIndexAt0014;
			state.CurrentDurationAt0034 = state.Scheduled.DurationAt0020;
		}

		public void BroadcastAppliedWeather( int valueAt001c, int durationAt0020, int weatherTypeAt0018 ) =>
			Calls.Add( $"broadcast:{valueAt001c}:{durationAt0020}:{weatherTypeAt0018}" );

		public void Call00642770( WeatherMonthlyState state )
		{
			Calls.Add( "generate" );
			state.Scheduled.WeatherTypeAt0018 = _generatedType;
			state.Scheduled.IsPendingAt0024 = 1;
		}

		public void QueueAdvisorResponse( int responseId ) => Calls.Add( $"advisor:{responseId}" );
	}
}
