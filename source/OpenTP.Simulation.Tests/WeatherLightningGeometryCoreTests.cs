using OpenTP.Simulation.Weather;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class WeatherLightningGeometryCoreTests
{
	[Fact]
	public void ReadsUnsignedDimensionsThenConsumesFourRandomValuesInCoordinateOrder()
	{
		var environment = new CapturedEnvironment(
			0x20000000u,
			0x20000000u,
			0u,
			0x20000000u );
		environment.Dimensions[WeatherLightningGeometryCore.MapLogicalWidthAddress] = 10;
		environment.Dimensions[WeatherLightningGeometryCore.MapLogicalHeightAddress] = 20;

		WeatherLightningGeometry geometry = WeatherLightningGeometryCore.Generate( 17, environment );

		Assert.Equal( new WeatherVector3( 50.0f, 0.0f, 100.0f ), geometry.First );
		Assert.Equal( new WeatherVector3( 0.0f, 300.0f, 100.0f ), geometry.Second );
		Assert.Equal(
			new[]
			{
				"dimension:a2abe4", "dimension:a2ac44",
				"random:536870912", "random:536870912", "random:0", "random:536870912",
			},
			environment.Calls );
	}

	[Fact]
	public void ClampsOnlyGroundPointAfterComputingUnclampedEndpoint()
	{
		var environment = new CapturedEnvironment( 0u, 0u, 0u, 0u );
		environment.Dimensions[WeatherLightningGeometryCore.MapLogicalWidthAddress] = 128;
		environment.Dimensions[WeatherLightningGeometryCore.MapLogicalHeightAddress] = 128;

		WeatherLightningGeometry geometry = WeatherLightningGeometryCore.Generate( 0, environment );

		Assert.Equal( new WeatherVector3( 1.0f, 0.0f, 1.0f ), geometry.First );
		Assert.Equal( new WeatherVector3( -50.0f, 300.0f, -50.0f ), geometry.Second );
	}

	[Fact]
	public void MasksTheHighTwoRandomBits()
	{
		var low = new CapturedEnvironment( 1u, 2u, 3u, 4u );
		var high = new CapturedEnvironment( 0xc0000001u, 0x80000002u, 0x40000003u, 0xc0000004u );
		foreach ( CapturedEnvironment environment in new[] { low, high } )
		{
			environment.Dimensions[WeatherLightningGeometryCore.MapLogicalWidthAddress] = 128;
			environment.Dimensions[WeatherLightningGeometryCore.MapLogicalHeightAddress] = 96;
		}

		Assert.Equal(
			WeatherLightningGeometryCore.Generate( -1, low ),
			WeatherLightningGeometryCore.Generate( int.MaxValue, high ) );
	}

	[Fact]
	public void TreatsMapDimensionsAsUnsignedDwords()
	{
		var environment = new CapturedEnvironment(
			0x20000000u,
			0x20000000u,
			0x20000000u,
			0x20000000u );
		environment.Dimensions[WeatherLightningGeometryCore.MapLogicalWidthAddress] = 0x80000000u;
		environment.Dimensions[WeatherLightningGeometryCore.MapLogicalHeightAddress] = 1;

		WeatherLightningGeometry geometry = WeatherLightningGeometryCore.Generate( 0, environment );

		Assert.Equal( 10737418240.0f, geometry.First.X );
		Assert.Equal( 5.0f, geometry.First.Z );
		Assert.Equal( 10737418240.0f, geometry.Second.X );
		Assert.Equal( 5.0f, geometry.Second.Z );
	}

	private sealed class CapturedEnvironment : IWeatherLightningGeometryEnvironment
	{
		private readonly Queue<uint> _randomValues;

		public CapturedEnvironment( params uint[] randomValues ) =>
			_randomValues = new Queue<uint>( randomValues );

		public Dictionary<int, uint> Dimensions { get; } = [];
		public List<string> Calls { get; } = [];

		public uint ReadMapDimensionDword( int absoluteAddress )
		{
			Calls.Add( $"dimension:{absoluteAddress:x}" );
			return Dimensions.GetValueOrDefault( absoluteAddress );
		}

		public uint NextParkMapRandom006493e0()
		{
			uint value = _randomValues.Dequeue();
			Calls.Add( $"random:{value}" );
			return value;
		}
	}
}
