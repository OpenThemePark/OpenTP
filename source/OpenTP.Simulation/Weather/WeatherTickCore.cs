namespace OpenTP.Simulation.Weather;

public interface IWeatherTickEnvironment :
	IWeatherIntensityTickEnvironment,
	IWeatherLightningTickEnvironment,
	IWeatherResetTickEnvironment
{
}

/// <summary>Exact composed body of WeatherSystem_Tick at Game.exe:0064223b-006424a5.</summary>
public static class WeatherTickCore
{
	public static void Tick( WeatherMonthlyState state, IWeatherTickEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		WeatherIntensityTickCore.Tick( state, environment );
		WeatherLightningTickCore.Tick( state, environment );
		WeatherResetTickCore.Tick( state, environment );
	}
}
