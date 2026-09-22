namespace OpenTP.Simulation.Weather;

public interface IWeatherThunderSoundEnvironment
{
	int ReadSoundCategoryHandle( int absoluteAddress );
	void PlaySoundAtPosition00652860(
		int dispatchParameter,
		int categoryHandle,
		int soundId,
		int x,
		int y,
		int z );
}

/// <summary>Exact thunder position conversion and sound call at Game.exe:006423fb-00642425.</summary>
public static class WeatherThunderSoundCore
{
	public const int AmbientSoundCategoryAddress = 0x00ae0118;
	public const int ThunderSoundId = 0x20;

	public static void Play( WeatherVector3 position, IWeatherThunderSoundEnvironment environment )
	{
		ArgumentNullException.ThrowIfNull( environment );

		int z = FtolLowDword( position.Z );
		int y = FtolLowDword( position.Y );
		int x = FtolLowDword( position.X );
		int categoryHandle = environment.ReadSoundCategoryHandle( AmbientSoundCategoryAddress );
		environment.PlaySoundAtPosition00652860( 0, categoryHandle, ThunderSoundId, x, y, z );
	}

	public static int FtolLowDword( float value )
	{
		const float positiveLimit = 9223372036854775808.0f;
		const float negativeLimit = -9223372036854775808.0f;
		if ( float.IsNaN( value ) || value >= positiveLimit || value < negativeLimit )
			return 0;

		long truncated = (long)Math.Truncate((double)value);
		return unchecked((int)truncated);
	}
}
