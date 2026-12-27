using OpenTP;
using Xunit;

public class CoasterPlacementTests
{
	private static readonly CosPylon Sample = new( new( 8, -1, true, false ), 0xC7, 2, 1, .5f, .25f, -.5f, [42] );

	// Captured by tools/native_coaster_placement_x86.py from the Inc .cos reader.
	[Theory]
	[InlineData( 0, -1, 8, 1065353216 )]
	[InlineData( 90, -8, -1, 1076135918 )]
	[InlineData( 180, 1, -8, 1082427374 )]
	[InlineData( 270, 8, 1, 1085721572 )]
	public void TurnsTheFileCellAndYawWithoutChangingTrackProperties( int angle, int row, int column, int yawBits )
	{
		var expected = Sample with
		{
			Cell = new CosCell( row, column, true, false ),
			ValueE0 = BitConverter.Int32BitsToSingle( yawBits ),
		};
		Assert.Equal( expected, CoasterPlacement.ToMap( Sample, angle ) );
	}

	[Theory]
	[InlineData( 0, -0.0f, 0 )]
	[InlineData( 90, -1.5707963705062866f, 613040128 )]
	[InlineData( 180, -3.1415927410125732f, 621428736 )]
	[InlineData( 270, 1.6211806535720825f, 1087024283 )]
	public void PreservesNativeYawAtCancellationAndHalfway( int angle, float yaw, int bits )
	{
		var turned = CoasterPlacement.ToMap( Sample with { ValueE0 = yaw }, angle );
		Assert.Equal( bits, BitConverter.SingleToInt32Bits( turned.ValueE0 ) );
	}

	[Fact]
	public void OnlyAnExactUneditedLegacyDesignCanMigrate()
	{
		var p = new SavedPylon( 8, -1, 2, 1, 1 ) { Loft = .5f, Pitch = -.5f, Bank = .25f };
		var track = new SavedTrack { Closed = true, Pylons = [p, p] };
		bool Matches() => CoasterPlacement.MatchesLegacyDesign( track, [Sample, Sample] );
		Assert.True( Matches() );
		foreach ( var different in new[] { p with { X = 0 }, p with { Y = 0 }, p with { Level = 0 },
			p with { Yaw = null }, p with { Loft = null }, p with { Loop = 2 }, p with { Pitch = 0 }, p with { Bank = 0 } } )
		{
			track.Pylons[1] = different;
			Assert.False( Matches() );
		}
		track.Pylons[1] = p;
		track.Edited = true;
		Assert.False( Matches() );
		track.Edited = false;
		track.Closed = false;
		Assert.False( Matches() );
		track.Closed = true;
		track.StationStart = 0;
		Assert.False( Matches() );
		track.StationStart = 1;
		Assert.False( Matches() );
		track.StationStart = null;
		track.Pylons.RemoveAt( 1 );
		Assert.False( Matches() );
	}
}
