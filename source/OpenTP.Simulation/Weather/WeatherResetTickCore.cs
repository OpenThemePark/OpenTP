namespace OpenTP.Simulation.Weather;

public interface IWeatherResetTickEnvironment
{
	byte ReadResetFlagAt009d5278();
	void WriteResetFlagAt009d5278( byte value );
	void Call00642a80( WeatherMonthlyState state, WeatherMonthlyDescriptorState descriptor );
}

/// <summary>Exact reset suffix of WeatherSystem_Tick at Game.exe:00642437-006424a5.</summary>
public static class WeatherResetTickCore
{
	public static void Tick( WeatherMonthlyState state, IWeatherResetTickEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( environment.ReadResetFlagAt009d5278() != 1 )
			return;

		var saved = new WeatherMonthlyDescriptorState
		{
			MonthIndexAt0014 = state.CurrentMonthIndexAt0028,
			WeatherTypeAt0018 = state.CurrentWeatherTypeAt002c,
			ValueAt001c = state.CurrentValueAt0030,
			DurationAt0020 = state.CurrentDurationAt0034,
			IsPendingAt0024 = 1,
		};
		state.CurrentIntensityAt0044 = 0;
		int savedTarget = state.TargetIntensityAt0048;

		var normal = new WeatherMonthlyDescriptorState
		{
			MonthIndexAt0014 = 0,
			WeatherTypeAt0018 = 0,
			ValueAt001c = 0x50,
			DurationAt0020 = 2,
			IsPendingAt0024 = 1,
		};
		environment.Call00642a80( state, normal );
		environment.WriteResetFlagAt009d5278( 0 );
		environment.Call00642a80( state, saved );
		state.TargetIntensityAt0048 = savedTarget;
	}
}
