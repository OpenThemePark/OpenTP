using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Timing;

namespace OpenTP.Simulation.Weather;

/// <summary>Inc SAM bindings built by 00418f60. The extra December row is intentional.</summary>
public sealed class IncWeatherSettings
{
	private readonly Dictionary<int, int> _values = new();
	private readonly int[] _arrival = new int[5];
	private IncWeatherSettings() { }

	public int Read( int address ) => _values[address];
	public int ArrivalPercent( int type ) => _arrival[type];

	public static IncWeatherSettings? ReadSam( Func<string, string?> read )
	{
		var config = new IncWeatherSettings();
		bool complete = true;
		int Required( string key )
		{
			if ( int.TryParse( read( key ), out int value ) ) return value;
			complete = false;
			return 0;
		}

		// 005bcdde..005bce35, jump table 005bcf08. SAM order is rain,
		// storm, snow, heatwave; weather +0x70 puts heatwave first.
		string[] kinds = ["Heatwave", "Rain", "Storm", "Snow"];
		config._arrival[0] = 100;
		for ( int i = 0; i < kinds.Length; i++ )
		{
			config._arrival[i + 1] = Required( $"Arrival.{kinds[i]}PercentageModifier" );
			for ( int j = 0; j < 4; j++ )
				config._values[0xa024a0 + 16 * j + 4 * i] =
					Required( $"Seasons[{j}].PercentageChanceFor{kinds[i]}" );
		}

		// 00419fb1..bb stores max(index+1) after the array. 00419830
		// initialises the next two SAM words to 0 and 1 when absent.
		config._values[0xa024e0] = 4;
		config._values[0xa024e4] = read( "Weather.DaysOfWarning" ) == null ? 0 : Required( "Weather.DaysOfWarning" );
		config._values[0xa024e8] = read( "Weather.DaysBetweenChanges" ) == null ? 1 : Required( "Weather.DaysBetweenChanges" );
		config._values[0xa024ec] = Required( "Weather.YearsBeforeFirstFreakWeather" );
		string[] bounds = ["NormalHigh", "NormalLow", "HeatWaveHigh", "HeatWaveLow",
			"SnowLow", "SnowHigh", "RainLow", "RainHigh", "LightningLow", "LightningHigh"];
		for ( int i = 0; i < bounds.Length; i++ )
			config._values[0xa02504 + 4 * i] = Required( "WeatherEffects.QualityFor" + bounds[i] );

		foreach ( var (low, high) in new[] { (0xa02508, 0xa02504), (0xa02510, 0xa0250c),
			(0xa02514, 0xa02518), (0xa0251c, 0xa02520), (0xa02524, 0xa02528) } )
			if ( config.Read( low ) >= config.Read( high ) ) return null;
		return complete ? config : null;
	}
}

/// <summary>Monthly Inc forecast and applied descriptor. The renderer owns transient particles and audio.</summary>
public sealed class IncWeatherCalendar : IWeatherMonthlyEnvironment, IWeatherScheduleGenerationEnvironment
{
	public sealed record Forecast( int Month, int Kind, int Quality, int Duration );
	public sealed record Snapshot( uint Random, Forecast Current, Forecast? Pending );

	private readonly IncWeatherSettings _settings;
	private readonly WeatherMonthlyState _state = new();
	private MsvcRandom _random;
	private int _month, _years;
	public int Kind => _state.WeatherTypeAt0070;
	public int ArrivalPercent => _settings.ArrivalPercent( Kind );
	public event Action<int>? Changed;

	public IncWeatherCalendar( IncWeatherSettings settings, uint seed )
	{
		_settings = settings;
		_random = new MsvcRandom( seed );
		// 00641467..7e. The constructor applies a clear record with no forecast.
		SetCurrent( new( -1, 0, 80, 0 ) );
	}

	public void MonthChanged( GameTimeCalendarFields date, long elapsedTicks )
	{
		// 00641f94..b5 and 0064277c..9a -> 006089c0 -> 007d9217..29:
		// SYSTEMTIME.wMonth, one-based, independent of the calendar's internal index.
		_month = date.ZeroBasedMonth + 1;
		_years = (int)(elapsedTicks / (365L * TimeSpan.TicksPerDay)); // 00608e53..5f
		// The first message in a new park is February. A legacy save without a
		// forecast waits for the next equivalent boundary; no prior rolls replay.
		if ( _state.CurrentMonthIndexAt0028 == -1 && _state.Scheduled.IsPendingAt0024 == 0 &&
			_month is not (2 or 5 or 8 or 11) ) return;
		WeatherMonthlyCore.ReceiveMessage( WeatherMonthlyCore.MonthChangedMessage, _state, this );
	}

	public Snapshot Capture()
	{
		var s = _state.Scheduled;
		return new( _random.State,
			new( _state.CurrentMonthIndexAt0028, _state.CurrentWeatherTypeAt002c,
				_state.CurrentValueAt0030, _state.CurrentDurationAt0034 ),
			s.IsPendingAt0024 == 0 ? null : new( s.MonthIndexAt0014, s.WeatherTypeAt0018, s.ValueAt001c, s.DurationAt0020 ) );
	}

	public bool Restore( Snapshot snapshot )
	{
		static bool Valid( Forecast f ) => f is { Month: 3 or 6 or 9 or 12, Kind: >= 0 and <= 4, Duration: 3 };
		if ( snapshot.Current != new Forecast( -1, 0, 80, 0 ) && !Valid( snapshot.Current ) ||
			snapshot.Pending is { } p && !Valid( p ) ) return false;
		_random = new MsvcRandom( snapshot.Random );
		SetCurrent( snapshot.Current );
		var s = _state.Scheduled;
		s.IsPendingAt0024 = 0;
		if ( snapshot.Pending is { } next )
		{
			s.MonthIndexAt0014 = next.Month;
			s.WeatherTypeAt0018 = next.Kind;
			s.ValueAt001c = next.Quality;
			s.DurationAt0020 = next.Duration;
			s.IsPendingAt0024 = 1;
		}
		return true;
	}

	private void SetCurrent( Forecast f ) => WeatherApplyCore.ApplyDescriptor( _state,
		new() { MonthIndexAt0014 = f.Month, WeatherTypeAt0018 = f.Kind, ValueAt001c = f.Quality, DurationAt0020 = f.Duration } );

	public int GetCurrentMonthIndex006089c0() => _month;
	public int Call00608dc0() => _years;
	public int ReadConfigDword( int address ) => _settings.Read( address );

	void IWeatherMonthlyEnvironment.Call00642770( WeatherMonthlyState state ) =>
		WeatherScheduleGeneratorCore.Call00642770( state.Scheduled, this, _random );

	// Only the descriptor prefix of 00642a80. The renderer does not consume
	// native wind angles or advance the shared park random cell.
	void IWeatherMonthlyEnvironment.Call00642a80( WeatherMonthlyState state ) =>
		WeatherApplyCore.ApplyDescriptor( state, state.Scheduled );
	void IWeatherMonthlyEnvironment.BroadcastAppliedWeather( int value, int duration, int type ) => Changed?.Invoke( type );
	// The advisor's weather responses have not been integrated into the speech queue.
	void IWeatherMonthlyEnvironment.QueueAdvisorResponse( int responseId ) { }
}
