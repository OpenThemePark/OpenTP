namespace OpenTP.Simulation.Weather;

public interface IWeatherEffectModeEnvironment
{
	void Call006ea8b0( int mode );
	int StartAmbientWeatherSound00652860();
	void StopSound00652d00( int handle );
	void Call006ea910( int value );
}

/// <summary>Exact weather effect-mode transition at Game.exe:00642ed0-00642f70.</summary>
public static class WeatherEffectModeCore
{
	public static void Call00642ed0(
		WeatherMonthlyState state,
		int mode,
		IWeatherEffectModeEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		state.EffectModeAt006c = mode;
		if ( mode == 0 )
		{
			environment.Call006ea8b0( 1 );
			if ( state.AmbientSoundHandleAt0068 == 0 )
				state.AmbientSoundHandleAt0068 = environment.StartAmbientWeatherSound00652860();
		}
		else if ( mode == 1 )
		{
			environment.Call006ea8b0( 2 );
			StopAmbientSoundIfActive( state, environment );
		}
		else if ( mode == 2 )
		{
			state.CurrentIntensityAt0044 = 0;
			environment.Call006ea910( 0 );
			StopAmbientSoundIfActive( state, environment );
		}
	}

	private static void StopAmbientSoundIfActive(
		WeatherMonthlyState state,
		IWeatherEffectModeEnvironment environment )
	{
		if ( state.AmbientSoundHandleAt0068 == 0 )
			return;

		environment.StopSound00652d00( state.AmbientSoundHandleAt0068 );
		state.AmbientSoundHandleAt0068 = 0;
	}
}
