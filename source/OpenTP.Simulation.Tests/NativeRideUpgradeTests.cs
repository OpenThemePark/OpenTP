using System.Text.Json;
using OpenTP.Simulation.Visitors;
using Xunit;
using Upgrade = OpenTP.Simulation.Visitors.NativeRideUpgrade;

namespace OpenTP.Simulation.Tests;

// Inc Game.exe SHA-256 6cfe1937...b7d46b7. Prices, work counters and level
// transitions checked with the original 00595183, 005da150 and 005e2910 slices.
public sealed class NativeRideUpgradeTests
{
	// Arabian rides/Rides.sam overlaid with apcoast.sam (3180).
	private static readonly Upgrade.Tier[] Palace =
	[
		new( 0, 0, 60, 4, 3 ),
		new( 250, 2, 75, 5, 3 ),
		new( 250, 4, 90, 6, 3 ),
	];
	private static readonly Upgrade.Limits Bounds = new( 1, 6, 1, 10 );

	[Theory]
	[InlineData( 0, 0, null )]
	[InlineData( 0, 1, -1 )]
	[InlineData( 0, 2, -1 )]
	[InlineData( 1, 1, null )]
	[InlineData( 1, 2, -2 )]
	[InlineData( 2, 3, null )]
	public void OnlyTheNextResearchedLevelIsOffered( int level, int researched, int? command )
		=> Assert.Equal( command, new Upgrade( (byte)level, false ).Offer( researched ) );

	[Theory]
	[InlineData( 0, 249, false )]
	[InlineData( 0, 250, false )]
	[InlineData( 0, 251, true )]
	[InlineData( 1, 249, false )]
	[InlineData( 1, 250, false )]
	[InlineData( 1, 251, true )]
	public void TheRequestRequiresMoreThanThePrice( int level, int balance, bool accepted )
	{
		var before = new Upgrade( (byte)level, false );
		var after = before.Request( -1 - level, 2, true, balance, Palace );
		Assert.Equal( accepted, after.Requested );
		Assert.Equal( before.Level, after.Level );
	}

	[Fact]
	public void InvalidCommandsAndCancellationHaveNoUpgradeEffects()
	{
		Upgrade built = default;
		Assert.Equal( built, built.Request( -1, 0, true, 500, Palace ) );
		Assert.Equal( built, built.Request( -1, 1, false, 500, Palace ) );
		Assert.Equal( built, built.Request( -2, 2, true, 500, Palace ) );
		Assert.Equal( built, built.Request( 1, 2, true, 500, Palace ) );
		var active = built.Request( -1, 2, true, 500, Palace );
		Assert.True( active.Requested );
		Assert.Null( active.Offer( 2 ) );
		Assert.Equal( active, active.Request( -2, 2, true, 500, Palace ) );
		Assert.Equal( built, active.Cancel() );
		Assert.Null( active.Cancel().Finish( Palace, Bounds ) );
	}

	[Theory]
	[InlineData( 0, 100f, 20, 80 )]
	[InlineData( 18000, 100f, 20, 70 )]
	[InlineData( 18000, 57.75f, 20, 70 )]
	[InlineData( 50000, 100f, 20, 50 )]
	[InlineData( 100000, 100f, 20, 20 )]
	[InlineData( 100001, 100f, 20, 20 )]
	[InlineData( 50000, 100f, 9, 200 )]
	[InlineData( 50000, 100f, 10, 50 )]
	[InlineData( 50000, 99.99f, 10, 51 )]
	[InlineData( 50000, 100f, -1, 50 )]
	public void MechanicDurationUsesTheNextTierAndTwoIntegerDivisions( int experience, float motivation, int wage, int factor )
	{
		Assert.Equal( factor, Upgrade.MechanicFactor( experience, wage, motivation ) );
		Assert.Equal( 2 * factor, new Upgrade( 0, true ).WorkTurns( Palace, experience, wage, motivation ) );
		Assert.Equal( 4 * factor, new Upgrade( 1, true ).WorkTurns( Palace, experience, wage, motivation ) );
	}

	[Fact]
	public void AReloadAtZeroStillOwesOneCompletionAndOneCharge()
	{
		var requested = default( Upgrade ).Request( -1, 2, true, 251, Palace );
		var remaining = requested.WorkTurns( Palace, 18000, 20, 100 );
		for ( int i = 0; i < 140; i++ )
			Assert.False( Upgrade.WorkTurn( ref remaining ) );
		Assert.Equal( 0, remaining );
		var resumed = JsonSerializer.Deserialize<Upgrade>( JsonSerializer.Serialize( requested ) );
		Assert.True( Upgrade.WorkTurn( ref remaining ) );
		var first = Assert.IsType<Upgrade.Completion>( resumed.Finish( Palace, Bounds ) );
		Assert.Equal( new Upgrade.Completion( new( 1, false ), 250, 75, 5, 3 ), first );
		Assert.Equal( 100f, first.Condition );
		Assert.Null( first.State.Finish( Palace, Bounds ) );
		var next = first.State.Request( -2, 2, true, 251, Palace );
		var second = Assert.IsType<Upgrade.Completion>( next.Finish( Palace, Bounds ) );
		Assert.Equal( new Upgrade.Completion( new( 2, false ), 250, 90, 6, 3 ), second );
		Assert.Null( second.State.Finish( Palace, Bounds ) );
		Assert.Null( second.State.Offer( 2 ) );
	}

	[Fact]
	public void CompletionReadsTheSelectedTierAndOnlyWritesPositiveInitialSettings()
	{
		Upgrade.Tier[] tiers = [default, new( 40, 0, 0, 0, -1 ), new( 90, 1, 120, 257, 12 )];
		var first = new Upgrade( 0, true ).Finish( tiers, Bounds );
		Assert.Equal( new Upgrade.Completion( new( 1, false ), 40, null, null, null ), first );
		var second = new Upgrade( 1, true ).Finish( tiers, new Upgrade.Limits( 2, 6, 1, 10 ) );
		Assert.Equal( new Upgrade.Completion( new( 2, false ), 90, 120, 2, 10 ), second );
		var unbounded = new Upgrade( 1, true ).Finish( tiers, new Upgrade.Limits( 0, 0, 1, 10 ) );
		Assert.Equal( 1, unbounded?.Capacity );
	}

	[Fact]
	public void MissingTierOrInvalidPendingLevelDoesNotInventSettings()
	{
		Assert.Throws<InvalidOperationException>( () => default( Upgrade ).WorkTurns( Palace, 0, 20, 100 ) );
		Assert.Throws<InvalidDataException>( () => new Upgrade( 0, true ).Finish( [], Bounds ) );
		Assert.Throws<InvalidDataException>( () => new Upgrade( 2, true ).Finish( Palace, Bounds ) );
	}
}
