namespace OpenTP.Simulation.Weather;

public interface IWeatherApplyEnvironment
{
	int ReadConfigDword( int absoluteAddress );
	void PlayWeatherAudio( int soundId );
	void Call00642ed0( WeatherMonthlyState state, int mode );
	void Call006ead60( float value );
	uint NextParkMapRandom006493e0();
	void Call006ea9a0( float angle, float factor );
	void RenderWeatherType( int weatherType );
}

/// <summary>Exact state/application orchestration at Game.exe:00642a80-00642da4.</summary>
public static class WeatherApplyCore
{
	public const int SnowMinimumAddress = 0x00a02514;
	public const int SnowMaximumAddress = 0x00a02518;
	public const int RainMinimumAddress = 0x00a0251c;
	public const int RainMaximumAddress = 0x00a02520;
	public const int MaximumIntensityAddress = 0x00a02540;

	public static void Call00642a80(
		WeatherMonthlyState state,
		WeatherMonthlyDescriptorState descriptor,
		IWeatherApplyEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( descriptor );
		ArgumentNullException.ThrowIfNull( environment );

		ApplyDescriptor( state, descriptor );

		switch ( descriptor.WeatherTypeAt0018 )
		{
			case 1:
				environment.PlayWeatherAudio( 0x3e );
				ApplyNormal( state, environment );
				break;

			case 2:
				environment.PlayWeatherAudio( 0x41 );
				ApplyPrecipitation(
					state,
					RainMaximumAddress,
					RainMinimumAddress,
					effectMode: 0,
					presentationValue: 5.0f,
					lightningActive: 0,
					environment );
				break;

			case 3:
				environment.PlayWeatherAudio( 0x47 );
				ApplyPrecipitation(
					state,
					RainMaximumAddress,
					RainMinimumAddress,
					effectMode: 0,
					presentationValue: 4.5f,
					lightningActive: 1,
					environment );
				break;

			case 4:
				environment.PlayWeatherAudio( 0x44 );
				ApplyPrecipitation(
					state,
					SnowMaximumAddress,
					SnowMinimumAddress,
					effectMode: 1,
					presentationValue: 0.8f,
					lightningActive: 0,
					environment );
				break;

			default:
				ApplyNormal( state, environment );
				break;
		}

		float factor = (float)unchecked(100 - state.CurrentValueCopyAt003c) * 0.01f;
		if ( factor < 0.0f )
			factor = 0.0f;
		else if ( factor > 1.0f )
			factor = 1.0f;
		state.FactorAt0078 = factor;

		float angle = WeatherAngleCore.Advance(
			state.AngleAt0074,
			environment.NextParkMapRandom006493e0() );
		state.AngleAt0074 = angle;
		environment.Call006ea9a0( angle, state.FactorAt0078 );
		environment.RenderWeatherType( state.WeatherTypeAt0070 );
	}

	// The presentation-only calendar shares the descriptor prefix of 00642a80.
	internal static void ApplyDescriptor( WeatherMonthlyState state, WeatherMonthlyDescriptorState descriptor )
	{
		state.CurrentMonthIndexAt0028 = descriptor.MonthIndexAt0014;
		state.CurrentValueAt0030 = descriptor.ValueAt001c;
		state.CurrentDurationAt0034 = descriptor.DurationAt0020;
		state.CurrentIsActiveAt0038 = 1;
		state.CurrentWeatherTypeAt002c = descriptor.WeatherTypeAt0018;
		state.CurrentValueCopyAt003c = descriptor.ValueAt001c;
		state.WeatherTypeAt0070 = state.CurrentWeatherTypeAt002c;
	}

	private static void ApplyNormal( WeatherMonthlyState state, IWeatherApplyEnvironment environment )
	{
		state.LightningActiveAt004c = 0;
		state.TargetIntensityAt0048 = 0;
		environment.Call00642ed0( state, 2 );
	}

	private static void ApplyPrecipitation(
		WeatherMonthlyState state,
		int maximumAddress,
		int minimumAddress,
		int effectMode,
		float presentationValue,
		byte lightningActive,
		IWeatherApplyEnvironment environment )
	{
		int maximum = environment.ReadConfigDword( maximumAddress );
		int minimum = environment.ReadConfigDword( minimumAddress );
		int range = unchecked(maximum - minimum);
		int percentage = range == 0
			? 100
			: unchecked(unchecked(state.CurrentValueCopyAt003c - minimum) * 100) / range;

		environment.Call00642ed0( state, effectMode );
		int maximumIntensity = environment.ReadConfigDword( MaximumIntensityAddress );
		int target = unchecked(unchecked(100 - percentage) * maximumIntensity) / 100;
		if ( target >= maximumIntensity )
			target = maximumIntensity;
		state.TargetIntensityAt0048 = target;
		environment.Call006ead60( presentationValue );
		state.LightningActiveAt004c = lightningActive;
	}
}
