namespace OpenTP.Simulation.Weather;

/// <summary>Five-field weather descriptor at entity offsets +0x14 through +0x24.</summary>
public sealed class WeatherMonthlyDescriptorState
{
	public int MonthIndexAt0014 { get; set; }
	public int WeatherTypeAt0018 { get; set; }
	public int ValueAt001c { get; set; }
	public int DurationAt0020 { get; set; }
	public byte IsPendingAt0024 { get; set; }
}

/// <summary>Weather fields read by the message-0x0c receiver branch.</summary>
public sealed class WeatherMonthlyState
{
	public WeatherMonthlyDescriptorState Scheduled { get; } = new();
	public int CurrentMonthIndexAt0028 { get; set; }
	public int CurrentWeatherTypeAt002c { get; set; }
	public int CurrentValueAt0030 { get; set; }
	public int CurrentDurationAt0034 { get; set; }
	public byte CurrentIsActiveAt0038 { get; set; }
	public int CurrentValueCopyAt003c { get; set; }
	public int CurrentIntensityAt0044 { get; set; }
	public int TargetIntensityAt0048 { get; set; }
	public byte LightningActiveAt004c { get; set; }
	public int LightningCountdownAt0050 { get; set; }
	public int LightningStrikeCountAt0054 { get; set; }
	public int ThunderDelayAt0058 { get; set; }
	public WeatherVector3 ThunderPositionAt005c { get; set; }
	public int AmbientSoundHandleAt0068 { get; set; }
	public int EffectModeAt006c { get; set; }
	public int WeatherTypeAt0070 { get; set; }
	public float AngleAt0074 { get; set; }
	public float FactorAt0078 { get; set; }
}

public readonly record struct WeatherVector3( float X, float Y, float Z );

public interface IWeatherMonthlyEnvironment
{
	int GetCurrentMonthIndex006089c0();
	void Call00642a80( WeatherMonthlyState state );
	void BroadcastAppliedWeather( int valueAt001c, int durationAt0020, int weatherTypeAt0018 );
	void Call00642770( WeatherMonthlyState state );
	void QueueAdvisorResponse( int responseId );
}

/// <summary>Exact message-0x0c branch at Game.exe:00641f60-00642167.</summary>
public static class WeatherMonthlyCore
{
	public const int MonthChangedMessage = 0x0c;

	public static void ReceiveMessage(
		int messageCode,
		WeatherMonthlyState state,
		IWeatherMonthlyEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( messageCode != MonthChangedMessage )
			return;

		int currentMonthIndex = environment.GetCurrentMonthIndex006089c0();
		WeatherMonthlyDescriptorState scheduled = state.Scheduled;
		if ( currentMonthIndex >= scheduled.MonthIndexAt0014 && scheduled.IsPendingAt0024 != 0 )
		{
			environment.Call00642a80( state );
			scheduled.IsPendingAt0024 = 0;
			environment.BroadcastAppliedWeather(
				scheduled.ValueAt001c,
				scheduled.DurationAt0020,
				scheduled.WeatherTypeAt0018 );
		}

		if ( scheduled.IsPendingAt0024 != 0 )
			return;

		int currentMonthOfYear = currentMonthIndex % 12 + 1;
		int currentWeatherEndMonth =
			unchecked(state.CurrentDurationAt0034 - 1 + state.CurrentMonthIndexAt0028) % 12 + 1;
		if ( currentMonthOfYear < currentWeatherEndMonth )
			return;

		environment.Call00642770( state );
		int responseId = scheduled.WeatherTypeAt0018 switch
		{
			1 => 0x154,
			2 => 0x157,
			3 => 0x15b,
			4 => 0x15a,
			_ => -1,
		};
		if ( responseId >= 0 )
			environment.QueueAdvisorResponse( responseId );
	}
}
