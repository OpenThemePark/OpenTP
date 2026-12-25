namespace OpenTP.Files.Tests;

public sealed class MusicSequenceTests
{
	private static string Music( string level )
		=> Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", "..",
			"OGData", "Data", "levels", level, "Music" ) );

	private static MusicMapFile Map( string level )
	{
		using var stream = File.OpenRead( Path.Combine( Music( level ), "cat_musicSFX.map" ) );
		return new MusicMapFile( stream );
	}

	private static MusicTracks Tracks( string level )
	{
		using var stream = File.OpenRead( Path.Combine( Music( level ), "MusicHD.sdt" ) );
		return new MusicTracks( stream );
	}

	[Theory]
	[InlineData( 0, 0 )]
	[InlineData( 1, 0 )]
	[InlineData( 43, 21 )]
	[InlineData( 178, 89 )]
	[InlineData( 1500, 89 )]
	public void Level_is_half_the_visitors_capped_at_89( int visitors, int level )
		=> Assert.Equal( level, MusicSequencer.LevelFromVisitors( visitors ) );

	[Theory]
	[InlineData( "arabian" )]
	[InlineData( "science" )]
	[InlineData( "water" )]
	[InlineData( "wIntro" )]
	[InlineData( "jungle" )]
	[InlineData( "fantasy" )]
	[InlineData( "hallow" )]
	[InlineData( "space" )]
	public void Shipped_maps_cover_every_level_without_a_fade( string level )
	{
		var map = Map( level );
		var tracks = Tracks( level );

		foreach ( var group in map.Groups )
		{
			Assert.NotEmpty( group.Samples );
			Assert.Equal( (0, 0), (group.FadeInMs, group.FadeOutMs) );
			for ( int value = 0; value <= 89; value++ )
				Assert.Single( group.Transitions, t => value >= t.Low && value <= t.High );
			Assert.All( group.Samples, s => Assert.InRange( s.Sound, 1, tracks.Count ) );
		}
	}

	[Fact]
	public void The_first_track_is_calm_and_the_next_follows_the_level()
	{
		var map = Map( "arabian" );
		int roll = 0;
		var sequencer = new MusicSequencer( map, () => roll );

		Assert.Contains( sequencer.Next( 89 )!.Value, map.Groups[0].Samples );
		foreach ( var (level, group) in new[] { (89, 5), (11, 1), (10, 0), (59, 4), (0, 0) } )
		{
			roll += 9000;
			var sample = sequencer.Next( level )!.Value;
			Assert.Equal( group, sequencer.Group );
			Assert.Contains( sample, map.Groups[group].Samples );
		}
	}

	[Fact]
	public void A_track_is_not_repeated_at_once()
	{
		var sequencer = new MusicSequencer( Map( "arabian" ), () => 0 );
		var first = sequencer.Next( 0 )!.Value;
		var second = sequencer.Next( 0 )!.Value;

		Assert.NotEqual( first.Sound, second.Sound );
		Assert.Equal( first.Sound, sequencer.Next( 0 )!.Value.Sound );
	}

	[Fact]
	public void Track_numbers_count_directory_positions()
	{
		var tracks = Tracks( "arabian" );

		Assert.Equal( 143, tracks.Count );
		Assert.Equal( "Level1-1.mp2", tracks.Name( 1 ) );
		// The shipped archive is unreadable from its 104th track on.
		Assert.True( tracks.Has( 103 ) );
		Assert.False( tracks.Has( 104 ) );
		Assert.Empty( tracks.Data( 104 ) );
	}

	[Fact]
	public void A_group_with_no_readable_track_borrows_a_calmer_one()
	{
		var map = Map( "arabian" );
		var tracks = Tracks( "arabian" );
		var sequencer = new MusicSequencer( map, () => 0xffff, tracks.Has );
		sequencer.Next( 0 );
		var sample = sequencer.Next( 89 )!.Value;

		Assert.Equal( 5, sequencer.Group );
		Assert.Contains( sample, map.Groups[4].Samples );
		Assert.True( tracks.Has( sample.Sound ) );
	}
}
