namespace OpenTP.Simulation.Weather;

/// <summary>Exact weather-angle arithmetic at Game.exe:00642cd2-00642d3b.</summary>
public static class WeatherAngleCore
{
	public static float Advance( float previousAngle, uint parkMapRandomValue )
	{
		uint remainder = parkMapRandomValue % 90u;
		float angle = (float)((double)previousAngle - 45.0 + remainder);
		if ( angle < 0.0f )
			angle = MathF.Abs( angle );
		return angle % 360.0f;
	}
}
