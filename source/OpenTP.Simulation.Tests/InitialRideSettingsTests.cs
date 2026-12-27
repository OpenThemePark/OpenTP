using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class InitialRideSettingsTests
{
	// tools/native_initial_ride_settings_x86.py exercises the actual constructor
	// at 005db892..005db9bb. A null result means no assignment.
	[Theory]
	[InlineData( 60, 1, 30, 1, 2, 1, 3, 60, 1, 3 )]
	[InlineData( 0, 1, 30, 1, 2, 1, 3, null, 1, 3 )]
	[InlineData( 75, 0, 30, 1, 2, 1, 3, 75, null, 3 )]
	[InlineData( 60, 2, 0, 1, 2, 1, 3, 60, 2, null )]
	[InlineData( 0, 0, 0, 1, 2, 1, 3, null, null, null )]
	[InlineData( -1, -2, -3, 1, 2, 1, 3, null, null, null )]
	[InlineData( 101, 1, 1, 2, 5, 3, 6, 101, 2, 3 )]
	[InlineData( 60, 6, 7, 2, 5, 3, 6, 60, 5, 6 )]
	[InlineData( 60, 2, 3, 2, 5, 3, 6, 60, 2, 3 )]
	[InlineData( 60, 5, 6, 2, 5, 3, 6, 60, 5, 6 )]
	[InlineData( 60, 4, 5, 2, 5, 3, 6, 60, 4, 5 )]
	[InlineData( 60, 8, 8, 0, 0, 0, 0, 60, 8, 0 )]
	[InlineData( 60, 8, 8, -3, 3, -3, 3, 60, 8, 3 )]
	[InlineData( 60, 8, 8, -4, 3, -4, 3, 60, 8, 3 )]
	[InlineData( 65537, 256, 257, 2, 5, 3, 6, 65537, 2, 3 )]
	[InlineData( 60, 260, 261, 2, 5, 3, 6, 60, 4, 5 )]
	[InlineData( 60, 256, 256, 0, 0, 0, 0, 60, 0, 0 )]
	[InlineData( 60, 3, 3, 260, 261, 262, 263, 60, 4, 6 )]
	[InlineData( 60, 1, 1, 4, 2, 5, 3, 60, 4, 5 )]
	[InlineData( 60, 7, 7, 4, 2, 5, 3, 60, 2, 3 )]
	[InlineData( 60, 9, 9, int.MaxValue, 1, 0, 10, 60, 9, 9 )]
	public void ConstructorWritesOnlyPositiveDefaultsAndBoundsTheirLowBytes(
		int initialSpeed, int initialCapacity, int initialDuration,
		int minCapacity, int maxCapacity, int minDuration, int maxDuration,
		int? speed, int? capacity, int? duration )
	{
		var tier = new NativeRideUpgrade.Tier( 0, 0, initialSpeed, initialCapacity, initialDuration );
		var limits = new NativeRideUpgrade.Limits( minCapacity, maxCapacity, minDuration, maxDuration );
		var settings = NativeRideUpgrade.InitialSettings( tier, limits );
		Assert.Equal( speed, settings.Speed );
		Assert.Equal( capacity, settings.Capacity );
		Assert.Equal( duration, settings.Duration );
	}

	[Fact]
	public void GhostTrainStartsWithThreeCyclesButRetainsItsExcitementDenominator()
	{
		// Arabian rides/ghost/ghost.sam. The excitement denominator stays at
		// InitDuration=30 even though the script must receive MaxDuration=3.
		var tier = new NativeRideUpgrade.Tier( 3900, 0, 60, 1, 30 );
		var settings = NativeRideUpgrade.InitialSettings( tier, new( 1, 2, 1, 3 ) );
		Assert.Equal( 1, settings.Capacity );
		Assert.Equal( 3, settings.Duration );
		Assert.Equal( 45, NativeRide.Rate( 60, 60, 60, settings.Duration.GetValueOrDefault(), tier.InitDuration ) );
	}
}
