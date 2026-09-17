namespace OpenTP.Simulation.Weather;

public interface IWeatherIntensityTickEnvironment
{
	int ReadConfigDword( int absoluteAddress );
	void Call00642ed0( WeatherMonthlyState state, int mode );
	void Call006ea910( int intensity );
	void Call00657200( int percentage );
	void RenderWeatherType( int weatherType );
}

/// <summary>Exact intensity/render prefix of WeatherSystem_Tick at Game.exe:0064223b-006422fe.</summary>
public static class WeatherIntensityTickCore
{
	public const int StepAddress = 0x00a024f0;
	public const int MaximumIntensityAddress = 0x00a02540;

	public static void Tick( WeatherMonthlyState state, IWeatherIntensityTickEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( state );
		ArgumentNullException.ThrowIfNull( environment );

		int target = state.TargetIntensityAt0048;
		if ( target < 0 )
			return;

		int current = state.CurrentIntensityAt0044;
		int difference = unchecked(current - target);
		int sign = difference >> 31;
		int absoluteDifference = unchecked((difference ^ sign) - sign);
		int step = environment.ReadConfigDword( StepAddress );
		if ( absoluteDifference >= step )
		{
			current = target > current
				? unchecked(current + step)
				: unchecked(current - step);
			state.CurrentIntensityAt0044 = current;

			int maximum = environment.ReadConfigDword( MaximumIntensityAddress );
			int clamped = current < 0 ? 0 : current;
			if ( clamped >= maximum )
				clamped = maximum;
			environment.Call006ea910( clamped );

			int percentage = unchecked(current * 100) / maximum;
			environment.Call00657200( percentage );
		}
		else if ( target == 0 )
		{
			environment.Call00642ed0( state, 2 );
			environment.Call00657200( 0 );
		}

		environment.RenderWeatherType( state.WeatherTypeAt0070 );
	}
}
