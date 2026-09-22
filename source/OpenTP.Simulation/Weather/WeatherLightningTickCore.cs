namespace OpenTP.Simulation.Weather;

public readonly record struct WeatherLightningGeometry(
	WeatherVector3 First,
	WeatherVector3 Second );

public interface IWeatherLightningTickEnvironment : IWeatherLightningGeometryEnvironment
{
	int ReadConfigDword( int absoluteAddress );
	void QueueLightningBolt006edc50( WeatherLightningGeometry geometry, int lifetimeMilliseconds, int generateVisualSeed );
	void LogLightning004d15a0();
	void PlayThunder00652860( WeatherVector3 position );
	void LogThunder004d15a0();
}

/// <summary>Exact lightning/thunder block of WeatherSystem_Tick at Game.exe:006422fe-00642437.</summary>
public static class WeatherLightningTickCore
{
	public const int CountdownDecrementAddress = 0x00a0252c;
	public const int CountdownModuloAddress = 0x00a02530;
	public const int LightningLifetimeAddress = 0x00a02534;
	public const int ThunderDelayBaseAddress = 0x00a02538;
	public const int ThunderDelayModuloAddress = 0x00a0253c;

	public static void Tick( WeatherMonthlyState state, IWeatherLightningTickEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		if ( state.LightningActiveAt004c == 0 )
		{
			state.LightningStrikeCountAt0054 = 0;
		}
		else
		{
			state.LightningCountdownAt0050 = unchecked(
				state.LightningCountdownAt0050 - environment.ReadConfigDword( CountdownDecrementAddress ));
			if ( state.LightningCountdownAt0050 < 0 )
			{
				WeatherLightningGeometry geometry = WeatherLightningGeometryCore.Generate(
					state.ThunderDelayAt0058,
					environment );
				environment.QueueLightningBolt006edc50(
					geometry,
					environment.ReadConfigDword( LightningLifetimeAddress ),
					1 );

				if ( state.ThunderDelayAt0058 <= 0 )
				{
					int delay = unchecked(
						environment.ReadConfigDword( ThunderDelayBaseAddress ) -
						state.LightningStrikeCountAt0054 );
					if ( delay < 0 )
						delay = 0;
					uint random = environment.NextParkMapRandom006493e0();
					uint modulo = unchecked((uint)environment.ReadConfigDword( ThunderDelayModuloAddress ));
					state.ThunderPositionAt005c = geometry.Second;
					state.ThunderDelayAt0058 = unchecked((int)(random % modulo) + delay);
				}

				state.LightningStrikeCountAt0054 = unchecked(state.LightningStrikeCountAt0054 + 1);
				environment.LogLightning004d15a0();
				uint countdownRandom = environment.NextParkMapRandom006493e0();
				uint countdownModulo = unchecked((uint)environment.ReadConfigDword( CountdownModuloAddress ));
				state.LightningCountdownAt0050 = unchecked((int)(countdownRandom % countdownModulo));
			}
		}

		state.ThunderDelayAt0058 = unchecked(state.ThunderDelayAt0058 - 1);
		if ( state.ThunderDelayAt0058 == 0 )
		{
			environment.PlayThunder00652860( state.ThunderPositionAt005c );
			environment.LogThunder004d15a0();
		}
	}
}
