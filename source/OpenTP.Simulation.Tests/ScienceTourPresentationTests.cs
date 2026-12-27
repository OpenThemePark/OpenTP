using System.Buffers.Binary;
using OpenTP.Simulation.FlyingRides;
using Xunit;
using Pose = OpenTP.Simulation.FlyingRides.ScienceTourFlight.Pose;

namespace OpenTP.Simulation.Tests;

public sealed class ScienceTourPresentationTests
{
	[Fact]
	public void SixDisplayedPosesMatchAllTheOriginalTransformCoefficients()
	{
		// tools/native_flyingride_science_draw.py. Mode 14 is Z, X, Y.
		var a = new Pose( new( 241500, 12900, 79500 ), 0, 0, 0 );
		var b = new Pose( new( 241950, 13040, 78415 ), 4090, 60, 3880 );
		var c = new Pose( new( 240179, -1754, 82300 ), 234, 3900, 757 );
		var d = new Pose( new( -15201, 17947, -838 ), 2048, 2400, 4052 );
		ScienceTourPresentation? displayed = null;
		void Check( Pose previous, Pose current, int elapsed, int heading, int pitch, int bank, string native )
		{
			var value = ScienceTourPresentation.Sample( previous, current, elapsed, displayed );
			Assert.Equal( (heading, pitch, bank), (value.Heading, value.Pitch, value.Bank) );
			var m = value.GodotMatrix();
			// Undo the Godot Z reflection before comparing to the native matrix.
			float[] actual =
			[
				m.M11, m.M12, -m.M13, m.M14, m.M21, m.M22, -m.M23, m.M24,
				-m.M31, -m.M32, m.M33, m.M34, m.M41, m.M42, -m.M43, m.M44
			];
			var bytes = Convert.FromHexString( native );
			for ( int i = 0; i < actual.Length; i++ )
				Assert.Equal( BinaryPrimitives.ReadInt32LittleEndian( bytes.AsSpan( i * 4 ) ),
					BitConverter.SingleToInt32Bits( actual[i] ) );
			displayed = value;
		}

		Check( c, a, 10, 0, 0, 0,
			"2ebdbbb300000000000080bf00000000000000000000803f00000080000000000000803f000000002ebdbbb3000000000040494400002c42008084430000803f" );
		Check( a, b, 31, 0, 3, 4070,
			"9f6a40bab74a233de2cb7fbf00000000a3aa96bccac07f3fcc51233d00000000e6f47f3f58c9963c0ab5bbb300000000004c4944bc3b2c42224684430000803f" );
		Check( b, c, 62, 58, 4075, 169,
			"8264593d902982be563777bf000000009801163eec64753f6a297abe00000000a0df7c3f029503be9c76b43d000000008c0249441ca8f641447f85430000803f" );
		Check( c, d, 154, 4081, 94, 4012,
			"8333bebd3697dc3dd4657dbf00000000fea609bf7bce543fde49103e000000005a87563f699a0b3f01fd9dbc00000000d8c5bc4356fd5942044402430000803f" );
		Check( d, b, 0, 3572, 3967, 4022,
			"69d128bf3606a33de15d3fbf000000009774123f52bf323f2854dcbe00000000b8b2f93e6c2036bf3f8801bf00000000f13e8743c6505f427a00c2420000803f" );
		displayed = null;
		Check( a, c, 62, 234, 3900, 757,
			"d25029bf9606a9be5e692cbf000000002a8b2b3f8fc1123e94723abf00000000ab85ac3e9ed86ebf7676013e0000000030264844e517bbc0ab2a89430000803f" );
	}
}
