using Godot;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Weather;
using System.Text.Json;

public partial class LevelLoader
{
	private ParkWeather? _weather;
	private IncWeatherCalendar? _incWeather;

	// This subscriber only projects weather after the accounting messages.
	private sealed class IncForecastReceiver( LevelLoader level, IncWeatherCalendar calendar ) : IParkMessageReceiver
	{
		public ushort EntityId => ushort.MaxValue;
		public void ReceiveParkMessage( int code, GameTimeCalendarFields date )
		{
			if ( code == WeatherMonthlyCore.MonthChangedMessage )
				calendar.MonthChanged( date, level.ParkTimeTicks );
		}
	}

	private void SetupIncWeather( string park )
	{
		if ( IsWorldPark || GameData.Active != OpenTP.GameTitle.Inc ||
			park is not ("science" or "water" or "arabian") || SamLoader.LoadIncWeather( park ) is not { } settings )
			return;
		// 006a1400 uses GetTickCount. This presentation stream deliberately
		// stays separate from the staff pool and the visitors' saved map RNG.
		_incWeather = new( settings, unchecked((uint)System.Environment.TickCount) );
		_incWeather.Changed += ShowIncWeather;
		Calendar.Messages.Register( new IncForecastReceiver( this, _incWeather ) );
	}

	private JsonElement? CaptureIncWeather() => _incWeather == null ? null :
		JsonSerializer.SerializeToElement( _incWeather.Capture() );

	private void RestoreIncWeather( JsonElement? saved )
	{
		if ( _incWeather == null || saved == null ) return;
		try
		{
			if ( saved.Value.Deserialize<IncWeatherCalendar.Snapshot>() is { } state && _incWeather.Restore( state ) )
			{
				if ( _incWeather.Kind != 0 ) ShowIncWeather( _incWeather.Kind );
				return;
			}
		}
		catch ( JsonException ) { }
		GD.PushWarning( "[Weather] Invalid optional forecast. Waiting for the next season." );
	}

	private void ShowIncWeather( int type )
	{
		// Type 1 has no precipitation. No native heat-haze effect in ParkWeather yet.
		var kind = type switch { 2 => ParkWeather.Kind.Rain, 3 => ParkWeather.Kind.Storm,
			4 => ParkWeather.Kind.Snow, _ => ParkWeather.Kind.Clear };
		if ( (kind != ParkWeather.Kind.Clear || GodotObject.IsInstanceValid( _weather )) &&
			GetViewport().GetCamera3D() is { } camera )
			SetWeather( kind, camera );
		GD.Print( $"[Weather] {CurrentLevel} turn {Calendar.Turn} type {type} effect {kind}" );
	}


	internal bool Raining => GodotObject.IsInstanceValid( _weather ) &&
		_weather?.Current is ParkWeather.Kind.Rain or ParkWeather.Kind.Storm;

	/// <summary>The park's weather; the level owns it and takes it down on reload.</summary>
	public ParkWeather Weather
	{
		get
		{
			if ( _weather == null || !GodotObject.IsInstanceValid( _weather ) )
				AddChild( _weather = new ParkWeather( this ) );
			return _weather;
		}
	}

	/// <summary>Changes the weather of the current park; the lobby has its own.</summary>
	public void SetWeather( ParkWeather.Kind kind, Camera3D camera )
	{
		if ( CurrentLevel is not ("lobby" or "menu") )
			Weather.Set( kind, camera );
	}
}
