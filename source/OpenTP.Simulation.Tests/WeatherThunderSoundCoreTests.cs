using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherThunderSoundCoreTests
{
	[Fact]
	public void TruncatesCoordinatesTowardZeroThenUsesAmbientSound32()
	{
		var environment = new CapturedEnvironment { CategoryHandle = 91 };

		WeatherThunderSoundCore.Play( new WeatherVector3( 12.9f, -4.9f, 6.1f ), environment );

		Assert.Equal(
			new[] { "category:ae0118", "play:0:91:32:12:-4:6" },
			environment.Calls );
	}

	[Theory]
	[InlineData( 12.9f, 12 )]
	[InlineData( -12.9f, -12 )]
	[InlineData( 2147483648.0f, int.MinValue )]
	[InlineData( 4294967296.0f, 0 )]
	[InlineData( float.NaN, 0 )]
	[InlineData( float.PositiveInfinity, 0 )]
	public void MatchesFtolQwordLowDwordBehavior( float value, int expected )
	{
		Assert.Equal( expected, WeatherThunderSoundCore.FtolLowDword( value ) );
	}

	private sealed class CapturedEnvironment : IWeatherThunderSoundEnvironment
	{
		public int CategoryHandle { get; set; }
		public List<string> Calls { get; } = [];

		public int ReadSoundCategoryHandle( int absoluteAddress )
		{
			Calls.Add( $"category:{absoluteAddress:x}" );
			return CategoryHandle;
		}

		public void PlaySoundAtPosition00652860(
			int dispatchParameter,
			int categoryHandle,
			int soundId,
			int x,
			int y,
			int z ) =>
			Calls.Add( $"play:{dispatchParameter}:{categoryHandle}:{soundId}:{x}:{y}:{z}" );
	}
}
