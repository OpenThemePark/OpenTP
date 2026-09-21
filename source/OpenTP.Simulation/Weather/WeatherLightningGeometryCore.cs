namespace OpenTP.Simulation.Weather;

public interface IWeatherLightningGeometryEnvironment
{
	uint ReadMapDimensionDword( int absoluteAddress );
	uint NextParkMapRandom006493e0();
}

/// <summary>Exact lightning geometry generator at Game.exe:00642550-006426f6.</summary>
public static class WeatherLightningGeometryCore
{
	public const int MapLogicalWidthAddress = 0x00a2abe4;
	public const int MapLogicalHeightAddress = 0x00a2ac44;
	public const uint RandomMask = 0x3fffffffu;

	private const double RandomScale = 1.0 / 1073741824.0;

	public static WeatherLightningGeometry Generate(
		int unusedThunderDelayAt0058,
		IWeatherLightningGeometryEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );
		_ = unusedThunderDelayAt0058;

		float maximumX = (float)((double)environment.ReadMapDimensionDword( MapLogicalWidthAddress ) * 10.0);
		float maximumZ = (float)((double)environment.ReadMapDimensionDword( MapLogicalHeightAddress ) * 10.0);

		float firstX = ScaleRandom( environment.NextParkMapRandom006493e0(), maximumX );
		float firstZ = ScaleRandom( environment.NextParkMapRandom006493e0(), maximumZ );
		float secondX = OffsetEndpoint( environment.NextParkMapRandom006493e0(), firstX );
		float secondZ = OffsetEndpoint( environment.NextParkMapRandom006493e0(), firstZ );

		if ( maximumX < firstX )
			firstX = maximumX;
		if ( firstX < 1.0f )
			firstX = 1.0f;
		if ( maximumZ < firstZ )
			firstZ = maximumZ;
		if ( firstZ < 1.0f )
			firstZ = 1.0f;

		return new WeatherLightningGeometry(
			new WeatherVector3( firstX, 0.0f, firstZ ),
			new WeatherVector3( secondX, 300.0f, secondZ ) );
	}

	private static float ScaleRandom( uint randomValue, float maximum )
	{
		double normalized = (randomValue & RandomMask) * RandomScale;
		return (float)(normalized * maximum);
	}

	private static float OffsetEndpoint( uint randomValue, float origin )
	{
		double normalized = (randomValue & RandomMask) * RandomScale;
		double offset = normalized * 100.0;
		return (float)((offset + origin) - 50.0);
	}
}
