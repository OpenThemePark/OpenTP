namespace OpenTP.Files.Tests;

public sealed class WorldLandSnapshotTests
{
	[Theory]
	[InlineData("science")]
	[InlineData("jungle")]
	public void No_extra_field_in_legacy_park( string level )
	{
		var json = new ParkSnapshot { Level = level }.ToJson();
		Assert.DoesNotContain("LandPurchases",json);
		Assert.Null(ParkSnapshot.FromJson(json).LandPurchases);
	}

	[Fact]
	public void Reverse_drag_and_purchase_order_survive_a_round_trip()
	{
		var save = new ParkSnapshot
		{
			Level = "jungle",
			LandPurchases = [new(71,47,63,39), new(63,47,71,51)],
			Account = new() { Balance = 0 },
			Paths = [new(47,66)],
		};
		var copy = ParkSnapshot.FromJson( save.ToJson() );
		Assert.Equal(save.LandPurchases,copy.LandPurchases);
		Assert.Equal(save.Paths,copy.Paths);
		Assert.Equal(0,copy.Account.Balance);
	}

	[Theory]
	[InlineData("science",63,39,71,47)]
	[InlineData("lobby",63,39,71,47)]
	[InlineData("jungle",-1,39,71,47)]
	[InlineData("jungle",63,39,127,47)]
	[InlineData("jungle",63,39,71,127)]
	[InlineData("jungle",63,39,65,47)]
	[InlineData("jungle",63,39,71,42)]
	[InlineData("jungle",63,39,70,47)]
	[InlineData("jungle",int.MinValue,0,int.MaxValue,2)]
	public void Invalid_or_foreign_land_is_rejected( string level,int x,int y,int endX,int endY )
	{
		var p = new ParkSnapshot { Level=level, LandPurchases=[new(x,y,endX,endY)] };
		Assert.Throws<InvalidDataException>(()=>ParkSnapshot.FromJson(p.ToJson()));
	}

	[Fact]
	public void Unbounded_sequences_are_rejected_before_map_replay()
	{
		var p = new ParkSnapshot { Level="jungle",
			LandPurchases=Enumerable.Repeat(new SavedLandPurchase(63,39,71,47),4097).ToList() };
		Assert.Throws<InvalidDataException>(()=>ParkSnapshot.FromJson(p.ToJson()));
	}
}
