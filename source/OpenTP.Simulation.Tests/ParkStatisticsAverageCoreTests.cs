using OpenTP.Simulation.Statistics;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class ParkStatisticsAverageCoreTests
{
	[Fact]
	public void GateReturnsZeroBeforeStartingEntityIteration()
	{
		var environment = new CapturedEnvironment { Gate = true };

		float result = ParkStatisticsEntityCounterCore.Call005af940( 0, environment );

		Assert.Equal( 0.0f, result );
		Assert.Equal( new[] { "0064fa30" }, environment.Calls );
	}

	[Fact]
	public void EligibleType1ValuesUseFtolLowByteThenX87IntegerAverage()
	{
		var environment = new CapturedEnvironment();
		environment.Entities.AddRange(
		[
			new ParkStatisticsEntityView( 1, 1, 0, 257.9f ),
			new ParkStatisticsEntityView( 2, 3, 0, 12.0f ),
			new ParkStatisticsEntityView( 3, 1, 0, -1.2f ),
		] );

		float result = ParkStatisticsEntityCounterCore.Call005af940( 0, environment );

		Assert.Equal( 128.0f, result );
		Assert.Equal(
			new[]
			{
				"0064fa30", "first", "resolve:1", "0060be00:1", "ftol:257.9",
				"add:1:0", "next:1", "resolve:2", "next:2", "resolve:3",
				"0060be00:3", "ftol:-1.2", "add:255:1", "next:3", "divide:256:2",
			},
			environment.Calls );
	}

	private sealed class CapturedEnvironment : IParkStatisticsAverageEnvironment
	{
		public bool Gate { get; set; }
		public List<ParkStatisticsEntityView> Entities { get; } = [];
		public List<string> Calls { get; } = [];

		public bool Call0064fa30() { Calls.Add( "0064fa30" ); return Gate; }
		public uint ReadElapsed00448ea0( ParkStatisticsCountCacheState cache ) => 0;
		public ushort GetFirstEntity00649060() { Calls.Add( "first" ); return Entities.Count == 0 ? (ushort)0 : Entities[0].Id; }
		public ParkStatisticsEntityView ResolveEntity( ushort id ) { Calls.Add( $"resolve:{id}" ); return Entities.Single( entity => entity.Id == id ); }
		public bool Call0060be00( ParkStatisticsEntityView entity ) { Calls.Add( $"0060be00:{entity.Id}" ); return true; }
		public int ReadConfigFieldAt0600Via0043c700( ushort valueAt0016 ) => 0;
		public ushort GetNextEntity006490a0( ParkStatisticsEntityView entity )
		{
			Calls.Add( $"next:{entity.Id}" );
			int index = Entities.IndexOf( entity );
			return index + 1 < Entities.Count ? Entities[index + 1].Id : (ushort)0;
		}
		public void ResetTimer00448da0( ParkStatisticsCountCacheState cache ) { }
		public int ConvertFloatWithFtol( float value ) { Calls.Add( FormattableString.Invariant( $"ftol:{value}" ) ); return (int)value; }
		public int AddIntegersWithX87AndFtol( int left, int right ) { Calls.Add( $"add:{left}:{right}" ); return left + right; }
		public float DivideIntegersWithX87ToFloat( int dividend, int divisor ) { Calls.Add( $"divide:{dividend}:{divisor}" ); return (float)dividend / divisor; }
	}
}
