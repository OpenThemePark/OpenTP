using System.Text.Json;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class IncWeatherCalendarTests
{
	// Water Standard.sam, checked by native_inc_weather_calendar.py including
	// the defaults and seasons count just past the fourth row.
	private static IncWeatherSettings Water( int years = 1 )
	{
		var data = new Dictionary<string, string>
		{
			["Weather.YearsBeforeFirstFreakWeather"] = years.ToString(),
			["Arrival.HeatwavePercentageModifier"] = "120", ["Arrival.RainPercentageModifier"] = "90",
			["Arrival.StormPercentageModifier"] = "80", ["Arrival.SnowPercentageModifier"] = "75",
			["WeatherEffects.QualityForNormalLow"] = "40", ["WeatherEffects.QualityForNormalHigh"] = "95",
			["WeatherEffects.QualityForHeatWaveLow"] = "95", ["WeatherEffects.QualityForHeatWaveHigh"] = "100",
			["WeatherEffects.QualityForSnowLow"] = "0", ["WeatherEffects.QualityForSnowHigh"] = "20",
			["WeatherEffects.QualityForRainLow"] = "0", ["WeatherEffects.QualityForRainHigh"] = "40",
			["WeatherEffects.QualityForLightningLow"] = "0", ["WeatherEffects.QualityForLightningHigh"] = "15"
		};
		for ( int i = 0; i < 4; i++ )
			foreach ( var kind in new[] { "Heatwave", "Rain", "Storm", "Snow" } )
				data[$"Seasons[{i}].PercentageChanceFor{kind}"] = "0";
		data["Seasons[0].PercentageChanceForSnow"] = "40";
		data["Seasons[1].PercentageChanceForRain"] = "25";
		data["Seasons[2].PercentageChanceForHeatwave"] = "5";
		data["Seasons[3].PercentageChanceForStorm"] = "5";
		return IncWeatherSettings.ReadSam( key => data.GetValueOrDefault( key ) )!;
	}

	private static void Close( IncWeatherCalendar weather, int year, int month ) =>
		weather.MonthChanged( new GameTimeCalendarFields( year, month - 1, 1 ),
			(new DateTime( year, month, 1 ) - new DateTime( 2000, 1, 1 )).Ticks );

	[Fact]
	public void GateAndInclusiveQuarterBoundariesUseOneBasedSystemMonth()
	{
		var weather = new IncWeatherCalendar( Water(), 6 );
		var applied = new List<int>();
		weather.Changed += applied.Add;
		Assert.Equal( new IncWeatherCalendar.Forecast( -1, 0, 80, 0 ), weather.Capture().Current );
		Assert.Null( weather.Capture().Pending );
		for ( int i = 2; i <= 12; i++ )
		{
			Close( weather, 2000, i );
			Assert.Equal( i % 3 == 2, weather.Capture().Pending != null );
		}
		Assert.Equal( new[] { 0, 0, 0, 0 }, applied );
		Close( weather, 2001, 1 );
		Close( weather, 2001, 2 );
		// Four normal draws, then 5206 % 100 and 2589 % 40.
		Assert.Equal( new IncWeatherCalendar.Forecast( 3, 2, 29, 3 ), weather.Capture().Pending );
		Assert.Equal( 100, weather.ArrivalPercent );
		Close( weather, 2001, 3 );
		Assert.Equal( 2, weather.Kind );
		Assert.Equal( 90, weather.ArrivalPercent );
		Assert.Null( weather.Capture().Pending );
	}

	[Fact]
	public void ColdRestoreOfPendingAndCurrentWeatherDoesNotConsumeAnotherRoll()
	{
		var live = new IncWeatherCalendar( Water(), 6 );
		var cold = new IncWeatherCalendar( Water(), 98 );
		for ( int year = 2000; year <= 2003; year++ )
			for ( int month = year == 2000 ? 2 : 1; month <= 12; month++ )
			{
				var snapshot = JsonSerializer.Deserialize<IncWeatherCalendar.Snapshot>( JsonSerializer.Serialize( live.Capture() ) )!;
				Assert.True( cold.Restore( snapshot ) );
				Assert.Equal( snapshot, cold.Capture() );
				Close( live, year, month );
				Close( cold, year, month );
				Assert.Equal( live.Capture(), cold.Capture() );
			}
	}

	[Fact]
	public void OlderParksWaitForNextForecastInsteadOfSchedulingAnUnreachableMonthThirteen()
	{
		var weather = new IncWeatherCalendar( Water(), 6 );
		var initial = weather.Capture();
		Close( weather, 2003, 12 );
		Close( weather, 2004, 1 );
		Assert.Equal( initial, weather.Capture() );
		Close( weather, 2004, 2 );
		Assert.Equal( 3, weather.Capture().Pending!.Month );
		Assert.False( weather.Restore( new( 42, new( 12, 12, 50, 3 ), null ) ) );
		Assert.Equal( 3, weather.Capture().Pending!.Month );
		Assert.Null( IncWeatherSettings.ReadSam( _ => null ) );
	}

	[Fact]
	public void DecemberReadsSeasonCountThenWeatherFields()
	{
		var settings = Water();
		Assert.Equal( new[] { 4, 0, 1, 1 }, Enumerable.Range( 0, 4 ).Select( i => settings.Read( 0xa024e0 + i * 4 ) ) );
		Assert.Equal( 3, Water( 3 ).Read( 0xa024ec ) );
		var weather = new IncWeatherCalendar( settings, 6 );
		// 58 % 100 does not qualify for the seasonal table.
		Close( weather, 2004, 11 );
		Assert.Equal( new IncWeatherCalendar.Forecast( 12, 0, 58, 3 ), weather.Capture().Pending );
	}

	[Theory]
	[InlineData( 0, 19 )]
	[InlineData( 1, 23 )]
	[InlineData( 2, 17 )]
	[InlineData( 3, 15 )]
	[InlineData( 4, 14 )]
	public void OriginalVehicleCountsAtScore480( int type, int expected )
	{
		// 005bcdde..005bce35 and 0086fab0, x87 control word 037f.
		Assert.Equal( expected, NativeArrival.Count( new( 1, 25, 20, 25 ), 480, Water().ArrivalPercent( type ), 0 ) );
	}
}
