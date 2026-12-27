namespace OpenTP.Files.Tests;

public sealed class WorldFeatureDateTests
{
	[Theory]
	[InlineData(null)]
	[InlineData(0L)]
	[InlineData(25920000000000L)]
	public void Optional_date_preserves_zero_and_omits_unknown( long? built )
	{
		var park = new ParkSnapshot
		{
			Level = "jungle",
			Objects = [new SavedObject { TypeId = 1403, WorldBuiltAtTicks = built }, new SavedObject { TypeId = 1101 }]
		};
		string json = park.ToJson();
		Assert.Equal( built.HasValue, json.Contains( "WorldBuiltAtTicks" ) );
		var copy = ParkSnapshot.FromJson( json );
		Assert.Equal( built, copy.Objects[0].WorldBuiltAtTicks );
		Assert.Null( copy.Objects[1].WorldBuiltAtTicks );
	}
}
