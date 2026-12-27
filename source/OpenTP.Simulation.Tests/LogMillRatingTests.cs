using System;
using System.Collections.Generic;
using SamplePoint = System.Numerics.Vector3;
using OpenTP.Simulation.Visitors;
using Xunit;

namespace OpenTP.Simulation.Tests;

// Synthetic three-unit steps, with expectations from the Game.exe equations.
public class LogMillRatingTests
{
	private static readonly SamplePoint X = 3 * SamplePoint.UnitX;
	private static readonly SamplePoint Z = 3 * SamplePoint.UnitZ;
	private static readonly SamplePoint Down = -3 * SamplePoint.UnitY;

	[Fact]
	public void MissingCircuitAndCircuitWithoutInteriorSamplesAreDistinct()
	{
		Assert.Equal( 0, LogMillRating.Excitement( [] ) );
		Assert.Equal( 50, LogMillRating.Excitement( [SamplePoint.Zero] ) );
		Assert.Equal( 50, LogMillRating.Excitement( [SamplePoint.Zero, X] ) );
		Assert.Equal( 51, LogMillRating.Excitement( [SamplePoint.Zero, X, 2 * X] ) );
	}

	[Fact]
	public void OnlyXIsSubtractedAsDiscomfort()
	{
		// 004806d9..004807aa: the same reversal adds 0 along X and 1 along Z.
		Assert.Equal( 51, LogMillRating.Excitement( [SamplePoint.Zero, X, SamplePoint.Zero] ) );
		Assert.Equal( 52, LogMillRating.Excitement( [SamplePoint.Zero, Z, SamplePoint.Zero] ) );
		Assert.Equal( 52, LogMillRating.Excitement( [SamplePoint.Zero, -Z, SamplePoint.Zero] ) );
	}

	[Fact]
	public void FallingAlongYAcceleratesBeforeScoringTheCurrentSample()
	{
		// 0047e6fd: descending speed 6.8, ascending speed floored to 5.
		Assert.Equal( 52, LogMillRating.Excitement( [SamplePoint.Zero, X, X + Down] ) );
		Assert.Equal( 51, LogMillRating.Excitement( [SamplePoint.Zero, X, X - Down] ) );
	}

	[Theory]
	[InlineData( 0.05f, 55 )]
	[InlineData( 0.06f, 54 )]
	public void TroughDragUsesTheNormalizedOutgoingSlope( float rise, int expected )
	{
		// 0047e685: step length 3, threshold height 3 * 0.01745.
		var bottom = X + 3 * Down;
		var crest = bottom + new SamplePoint( MathF.Sqrt( 9 - rise * rise ), rise, 0 );
		Assert.Equal( expected, LogMillRating.Excitement(
			[SamplePoint.Zero, X, X + Down, X + 2 * Down, bottom, crest, crest + Z, crest] ) );
	}

	[Fact]
	public void PeakPersistsAsTheLastValueDecaysAndTheResultTruncates()
	{
		// 004807d9, 004809d6: peak 2. Last 1.25 then 1.125 gives raw
		// 4.025 then 3.9625, on opposite sides of the 005e3ec3 cutoff.
		Assert.Equal( 52, LogMillRating.Excitement( [SamplePoint.Zero, Z, SamplePoint.Zero, -Z, -2 * Z] ) );
		Assert.Equal( 51, LogMillRating.Excitement( [SamplePoint.Zero, Z, SamplePoint.Zero, -Z, -2 * Z, -3 * Z] ) );
	}

	[Fact]
	public void SpeedSettingInterpolatesTheCapAndExcitementSaturates()
	{
		// 0047e520: caps 6, 37, 80.4, 130. The long drop makes the
		// default cap observable, and +104 saturates at the top setting.
		var samples = new List<SamplePoint> { SamplePoint.Zero, X };
		for ( int i = 1; i <= 50; i++ ) samples.Add( X + i * Down );
		var bottom = samples[^1];
		samples.Add( bottom + Z );
		samples.Add( bottom );
		Assert.Equal( 53, LogMillRating.Excitement( samples, 0 ) );
		Assert.Equal( 70, LogMillRating.Excitement( samples, 25 ) );
		Assert.Equal( 94, LogMillRating.Excitement( samples ) );
		Assert.Equal( 94, LogMillRating.Excitement( samples, 60 ) );
		Assert.Equal( 100, LogMillRating.Excitement( samples, 100 ) );
	}
}
