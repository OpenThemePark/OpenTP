using OpenTP.Simulation.Missions;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ChallengeSpeechTests
{
	[Theory]
	[InlineData( 2, 1022, 1028, 1031, 3 )]
	[InlineData( 3, 1081, 1087, 1090, 3 )]
	[InlineData( 4, 1042, 1048, 1051, 3 )]
	[InlineData( 5, 1098, 1102, 1104, 2 )]
	[InlineData( 6, 1066, 1072, 1075, 3 )]
	public void NoticeAndResultsCycleIndependentlyAfterSuccessfulPlayback( int sender, int notice, int won, int lost, int count )
	{
		var voice = new ChallengeSpeech();
		Assert.False( voice.Play( sender, null, _ => false ) );
		for ( int i = 0; i <= count; i++ )
			Assert.True( voice.Play( sender, null, id => id == notice + i % count ) );
		Assert.True( voice.Play( sender, true, id => id == won ) );
		Assert.True( voice.Play( sender, false, id => id == lost ) );
		Assert.True( voice.Play( sender, true, id => id == won + 1 ) );
		Assert.True( voice.Play( sender, null, id => id == notice + 1 ) );
		Assert.False( voice.Play( 1, null, _ => throw new System.InvalidOperationException() ) );
	}
}
