using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;
using Xunit;

namespace OpenTP.Simulation.Tests;

public partial class NativeVisitorsTests
{
	// Game.exe, 005db569, 006130b2..0061315a and 00690370.
	[Theory]
	[InlineData( 0, 0, 0, 25 )]
	[InlineData( 9, 5, 1, 25 )]
	[InlineData( 10, 9, 2, 25 )]
	[InlineData( 11, 12, 3, 28 )]
	[InlineData( 50, 19, 0, 127 )]
	[InlineData( 99, 15, 3, 252 )]
	[InlineData( 100, 7, 1, 255 )]
	[InlineData( 255, 2, 0, 255 )]
	public void BalloonColourAndLifeFollowTheNativeDrawAndQuality( int quality, int draw, int colour, int life )
		=> Assert.Equal( new NativeBalloon( colour, life ), NativeBalloon.Issue( (uint)draw, (byte)quality ) );

	[Fact]
	public void ArabianBalloonIsIssuedOnSettlementAndSurvivesTheSave()
	{
		var (visitors, park, _) = Build();
		var path = new NativeCell( 12, 25 );
		var shop = new NativeRide( 1, new RideSettings( 3206, 0, 130, true, 100, 100, 100, 20,
				Stall: new StallSettings( StallKind.Shop, 25, 15, 0, 0, 0, 0, 20 ), Price: 25 )
				{ IncAppearanceEffect = 1 },
			new NativeRideQueue( [path], path, path ), new Bellows() ) { Open = true, Exit = path, ExitDoor = path };
		var script = (Bellows)shop.Script;
		park.Attractions.Add( shop );
		for ( int i = 0; i < 3; i++ ) visitors.Spawn();
		Assert.DoesNotContain( "\"Balloon\"", JsonSerializer.Serialize( visitors.Capture() ) );
		for ( uint turn = 1; turn < 6000 && shop.Customers == 0; turn++ )
		{
			Assert.All( visitors.All, p => Assert.Null( p.Balloon ) );
			visitors.Tick( turn );
			script.Tick();
		}
		Assert.True( shop.Customers > 0 );
		Assert.Equal( 25 * shop.Customers, shop.Takings );
		Assert.Equal( 10 * shop.Customers, park.Sales );
		Assert.Equal( shop.Customers, visitors.All.Count( p => p.Balloon.HasValue ) );
		var guest = visitors.All.First( p => p.Balloon.HasValue );
		Assert.Equal( 1, guest.Purchases );
		Assert.InRange( guest.Balloon!.Value.Life, 126, 127 );
		var data = JsonSerializer.Serialize( visitors.Capture() );
		var (copy, _, _) = Build();
		copy.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( data )! );
		Assert.Equal( guest.Balloon, copy.All.Single( p => p.Id == guest.Id ).Balloon );
	}

	[Theory]
	[InlineData( 1, 0, 48 )]
	[InlineData( 2, 1, 63 )]
	[InlineData( 127, 126, 63 )]
	public void OnlyTheStaggeredTickConsumesLifeAndExpiryCostsMediumHappiness( int life, int left, int happiness )
	{
		var (source, _, _) = Build();
		var p = source.Spawn();
		source.Admit( p, new NativeCell( 10, 25 ) );
		var saved = source.Capture();
		saved.People[0] = saved.People[0] with { Balloon = new NativeBalloon( 3, life ), Happiness = 63 };
		var (copy, _, _) = Build();
		copy.Restore( saved );
		copy.Tick( (uint)p.Id );
		var guest = Assert.Single( copy.All );
		Assert.Equal( left, guest.Balloon?.Life ?? 0 );
		Assert.Equal( (float)happiness, guest.Happiness );
		copy.Tick( (uint)p.Id + 1 );
		Assert.Equal( left, guest.Balloon?.Life ?? 0 );
		Assert.Empty( copy.Litter );
	}

	[Fact]
	public void OldPurchasesAndDebtsDoNotCreateABalloonOnLoad()
	{
		var (seed, _, _) = Build();
		seed.Spawn();
		var old = seed.Capture();
		old.People[0] = old.People[0] with { Purchases = 7, Spent = 175, Owed = 25 };
		string saved = JsonSerializer.Serialize( old );
		Assert.DoesNotContain( "\"Balloon\"", saved );
		var (restored, _, _) = Build();
		restored.Restore( JsonSerializer.Deserialize<NativeVisitors.Snapshot>( saved )! );
		var guest = Assert.Single( restored.All );
		Assert.Null( guest.Balloon );
		Assert.Equal( 7, guest.Purchases );
		Assert.Equal( 175, guest.Spent );
		Assert.Equal( 25, Assert.Single( restored.Capture().People ).Owed );
		Assert.DoesNotContain( "\"Balloon\"", JsonSerializer.Serialize( restored.Capture() ) );
	}

	[Theory]
	[InlineData( -1, 1 )]
	[InlineData( 4, 1 )]
	[InlineData( 2, 0 )]
	[InlineData( 3, 256 )]
	public void InvalidBalloonStateCannotBeRestored( int colour, int life )
	{
		var (source, _, _) = Build();
		source.Spawn();
		var saved = source.Capture();
		saved.People[0] = saved.People[0] with { Balloon = new NativeBalloon( colour, life ) };
		Assert.Throws<InvalidDataException>( () => NativeVisitors.Validate( saved ) );
	}

	[Fact]
	public void BalloonHeightUsesTheNativeTwentyStepTableAndMovementDrop()
	{
		Assert.Equal( 1f, NativeBalloon.Height( 20, 0, 0, 0 ) );
		Assert.Equal( 1.3f, NativeBalloon.Height( 9, 1, 0, 0 ), 5 );
		Assert.Equal( 1f, NativeBalloon.Height( 19, 0, 0, 0 ) );
		Assert.Equal( 0.7f, NativeBalloon.Height( 9, 1, -0.2f, 0.1f ), 5 );
	}
}
