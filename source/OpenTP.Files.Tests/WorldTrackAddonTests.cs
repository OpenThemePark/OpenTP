using Xunit;

namespace OpenTP.Files.Tests;

public sealed class WorldTrackAddonTests
{
	// A complete Jungle 1150, starting with the two station sections.
	private static ParkSnapshot Save( int parent = 1150 ) => new()
	{
		Level = "jungle",
		Objects = [new SavedObject { TypeId = parent, Circuit = [
			new( 33, 19 ), new( 35, 19 ), new( 37, 19 ), new( 39, 19 ),
			new( 39, 21 ), new( 37, 21 ), new( 35, 21 ), new( 33, 21 ),
			new( 31, 21 ), new( 29, 21 ), new( 29, 19 ), new( 31, 19 )
		] }]
	};

	[Theory]
	[InlineData( 1500, 1, 7 )]
	[InlineData( 1500, 4, 7 )]
	[InlineData( 1500, 16, 7 )]
	[InlineData( 1500, 64, 7 )]
	[InlineData( 1501, 1, 7 )]
	[InlineData( 1501, 4, 7 )]
	[InlineData( 1501, 16, 6 )]
	[InlineData( 1501, 64, 6 )]
	[InlineData( 1502, 1, 6 )]
	[InlineData( 1502, 4, 7 )]
	[InlineData( 1502, 16, 7 )]
	[InlineData( 1502, 64, 6 )]
	public void FirstSectionMatchesNativeFootprint( int id, int direction, int first ) =>
		Assert.Equal( new SavedTrackAddon( id, first ), SavedTrackAddon.AtCursor( id, 7, direction ) );

	[Fact]
	public void OldParksOmitAttachments()
	{
		var save = Save();
		Assert.DoesNotContain( "TrackAddons", save.ToJson() );
		Assert.Null( ParkSnapshot.FromJson( save.ToJson() ).Objects.Single().TrackAddons );
	}

	[Fact]
	public void BothParentsAndRepeatedNonOverlappingAttachmentsRoundTrip()
	{
		var save = Save();
		save.Objects[0].TrackAddons = [new( 1500, 2 ), new( 1501, 5 ), new( 1500, 11 )];
		var boat = Save( 1160 ).Objects[0];
		boat.TrackAddons = [new( 1502, 7 )];
		save.Objects.Add( boat );
		var restored = ParkSnapshot.FromJson( save.ToJson() );
		Assert.Equal( save.Objects[0].TrackAddons, restored.Objects[0].TrackAddons );
		Assert.Equal( save.Objects[1].TrackAddons, restored.Objects[1].TrackAddons );
	}

	[Theory]
	[InlineData( 1150, 1500, 0 )]
	[InlineData( 1150, 1500, 1 )]
	[InlineData( 1150, 1500, 3 )]
	[InlineData( 1150, 1501, 2 )]
	[InlineData( 1150, 1501, 11 )]
	[InlineData( 1150, 1501, int.MaxValue )]
	[InlineData( 1150, 1500, int.MinValue )]
	[InlineData( 1150, 1502, 5 )]
	[InlineData( 1160, 1501, 5 )]
	[InlineData( 1160, 1500, 5 )]
	[InlineData( 3150, 1500, 5 )]
	[InlineData( 1150, 3502, 5 )]
	public void RejectStationCornerWrongParentOrBadSpan( int parent, int addon, int section )
	{
		var save = Save( parent );
		save.Objects[0].TrackAddons = [new( addon, section )];
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( save.ToJson() ) );
	}

	[Fact]
	public void RejectOverlapEvenWhenOnlyTheSecondSectionIsShared()
	{
		var save = Save();
		save.Objects[0].TrackAddons = [new( 1501, 6 ), new( 1500, 7 )];
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( save.ToJson() ) );
	}

	[Fact]
	public void RejectWrongIslandAndMissingCircuit()
	{
		var save = Save( 1160 );
		save.Objects[0].TrackAddons = [new( 1502, 6 )];
		save.Level = "water";
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( save.ToJson() ) );
		save.Level = "jungle";
		save.Objects[0].Circuit = null;
		Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( save.ToJson() ) );
	}
}
