using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherAngleCoreTests
{
	[Theory]
	[InlineData( 20.0f, 52u, 27.0f )]
	[InlineData( 10.0f, 5u, 30.0f )]
	[InlineData( 350.0f, 80u, 25.0f )]
	[InlineData( 45.0f, 90u, 0.0f )]
	public void PreservesUnsignedModuloAbsoluteValueAndFpremOrder(
		float previousAngle,
		uint randomValue,
		float expected )
	{
		Assert.Equal( expected, WeatherAngleCore.Advance( previousAngle, randomValue ) );
	}

	[Fact]
	public void TreatsHighBitRandomValueAsUnsigned()
	{
		float result = WeatherAngleCore.Advance( 45.0f, 0x80000000u );

		Assert.Equal( 38.0f, result );
	}
}
