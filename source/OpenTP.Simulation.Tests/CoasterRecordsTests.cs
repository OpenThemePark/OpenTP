using SamplePoint = System.Numerics.Vector3;
using OpenTP.Simulation.Missions;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class CoasterRecordsTests
{
	private static readonly CoasterSpeed.Rules Arabian = new( 1.5f, 1, 1, 5, 6, 130, false, .8f );
	private static SamplePoint[] Rail( params float[] y ) => y.Select( (v, i) => new SamplePoint( 3 * i, v, 0 ) ).ToArray();

	// tools/native_coaster_records_x86_oracle.py drives 0047e520 and 0047e5c0, including 004809c0.
	[Theory]
	[InlineData( 0, 6f, false )]
	[InlineData( 60, 80.4000015258789f, false )]
	[InlineData( 75, 99f, false )]
	[InlineData( 76, 100.23999786376953f, true )]
	[InlineData( 90, 117.5999984741211f, true )]
	[InlineData( 100, 130f, true )]
	public void ArabianDescentIsCappedByTheActualSetting( int setting, float expected, bool earns )
	{
		var rail = Rail( [500, .. Enumerable.Range( 0, 91 ).Select( i => 120f - i )] );
		float height = CoasterHeight.Measure( rail ), speed = CoasterSpeed.Measure( rail, Arabian, setting );
		Assert.Equal( 120f, height );
		Assert.Equal( expected, speed );
		var records = CoasterRecords.Evaluate( [new( 3, 3, true, true, true, height, speed )] );
		Assert.True( records.EarnsHeight );
		Assert.Equal( earns, records.EarnsSpeed );
	}

	[Fact]
	public void DirectionAndStationEndpointsMatchTheRatingPass()
	{
		var rules = Arabian with { Uphill = .5f, Downhill = 1.25f };
		Assert.Equal( 5f, CoasterSpeed.Measure( Rail( 500, 35, 40 ), rules, 90 ) );
		Assert.Equal( 60.875f, CoasterSpeed.Measure( Rail( 0, 20, 10, 5, 33, 7 ), rules, 90 ) );
		Assert.Equal( 40.625f, CoasterSpeed.Measure( Rail( 20, 10, 30, 11, 700 ), rules, 90 ) );
		Assert.Equal( 0f, CoasterSpeed.Measure( Rail( 20, 10 ), rules, 90 ) );
	}

	[Fact]
	public void OnlyATroughAppliesSlopeFriction()
	{
		var rules = Arabian with { PerHeight = .6f, Friction = .9f };
		var rail = Rail( 1, 50, 35, 36, 31, 31.01f, 30 );
		Assert.Equal( 17f, CoasterSpeed.Measure( rail, rules, 75 ) );
		Assert.Equal( 15.659998893737793f, CoasterSpeed.Measure( rail, rules with { Trough = true }, 75 ) );
	}

	[Fact]
	public void TrackSaveRetainsTheTwoIndependentFlagsAndDoesNotAwardUntouchedDesigns()
	{
		var park = new ParkSnapshot { Level = "arabian" };
		foreach ( var (edited, month) in new[] { (false, false), (true, false), (false, true), (true, true) } )
			park.Objects.Add( new SavedObject { TypeId = 3180,
				Track = new SavedTrack { Closed = true, Edited = edited, BeenAroundAtLeastAMonth = month } } );
		var saved = ParkSnapshot.FromJson( park.ToJson() ).Objects.Select( ride => ride.Track! ).ToArray();
		Assert.Equal( new[] { false, true, false, true }, saved.Select( track => track.Edited ) );
		Assert.Equal( new[] { false, false, true, true }, saved.Select( track => track.BeenAroundAtLeastAMonth ) );
		for ( int i = 0; i < saved.Length; ++i )
		{
			var track = saved[i];
			var eligible = CoasterRecords.Evaluate( [new( 3, 3, true, track.Edited, track.BeenAroundAtLeastAMonth, 120f, 130f )] );
			Assert.Equal( i == 3, eligible.EarnsSpeed );
			Assert.Equal( i == 3, eligible.EarnsHeight );
		}
	}

	[Fact]
	public void EachRecordHasIndependentMaximaAndRequiresBothPersistentFlags()
	{
		var ride = new CoasterRecords.Track( 3, 3, true, true, true, 110f, 100f );
		Assert.Equal( default, CoasterRecords.Evaluate( [ride with { EntityType = 1 },
			ride with { WhichTrackType = 2 }, ride with { CanLoad = false }, ride with { Edited = false },
			ride with { BeenAroundAtLeastAMonth = false }] ) );
		var below = CoasterRecords.Evaluate( [ride with { Height = 109.999f, Speed = 99.999f }] );
		Assert.False( below.EarnsHeight );
		Assert.False( below.EarnsSpeed );
		var both = CoasterRecords.Evaluate( [ride with { Height = 0 }, ride with { Speed = 0 }] );
		Assert.True( both.EarnsHeight );
		Assert.True( both.EarnsSpeed );
	}
}
