using System;
using System.Numerics;

namespace OpenTP.Simulation.FlyingRides;

/// <summary>006b50f0. One displayed pose, after interpolation and smoothing.
/// Stored coordinates use the native world frame. GodotMatrix carries the
/// Z reflection on input and output and the reflected translation.</summary>
public readonly record struct ScienceTourPresentation( float X, float Y, float Z, int Heading, int Pitch, int Bank )
{
	private const float CoordinateScale = 1f / 300f;
	private const float FrameScale = 1f / 62f;

	// 006a528c..006a52ac. The elapsed time starts at the last movement
	// boundary (every second 31 ms tick). Only the high side is clamped.
	public static ScienceTourPresentation Sample( ScienceTourFlight.Pose previous, ScienceTourFlight.Pose current,
		int elapsedMilliseconds, ScienceTourPresentation? displayed )
	{
		if ( displayed is not { } last )
			return new( current.Position.X * CoordinateScale, current.Position.Y * CoordinateScale,
				current.Position.Z * CoordinateScale, current.Heading, current.Pitch, current.Bank );

		double t = Math.Min( 2f, (float)(elapsedMilliseconds * (double)FrameScale) );
		float Coordinate( int from, int to, float rendered )
		{
			float sample = (float)((from + unchecked(to - from) * t) * CoordinateScale);
			return (float)((3d * rendered + sample) * 0.25d);
		}
		int Angle( int from, int to, int rendered, int divisor )
		{
			// Two distinct wrap rules. The first subtracts 4095 at >= 2048.
			// The second subtracts 4096 only at > 2048. Division truncates to zero.
			int delta = unchecked(to - from) & 4095;
			if ( delta >= 2048 ) delta -= 4095;
			int sample = FlyingRideNumericCore.FtolLowEax( (float)(from + delta * t) ) & 4095;
			rendered &= 4095;
			if ( sample - rendered > 2048 ) sample -= 4096;
			else if ( sample - rendered < -2048 ) sample += 4096;
			return ((rendered * (divisor - 1) + sample) / divisor) & 4095;
		}
		return new(
			Coordinate( previous.Position.X, current.Position.X, last.X ),
			Coordinate( previous.Position.Y, current.Position.Y, last.Y ),
			Coordinate( previous.Position.Z, current.Position.Z, last.Z ),
			Angle( previous.Heading, current.Heading, last.Heading, 4 ),
			Angle( previous.Pitch, current.Pitch, last.Pitch, 8 ),
			Angle( previous.Bank, current.Bank, last.Bank, 4 ) );
	}

	private static FlyingRideIslandState? Owner( ScienceTourFlight flight )
	{
		int id = flight.Context.ReadInt32( 0x9c );
		return id > 0 && flight.Phase != 0 ? flight.Table[id] : null;
	}

	private static ScienceTourPresentation? Last( FlyingRideIslandState image )
	{
		if ( image.Read( 0x124 ) != 0 ) return null;
		float Read( int at ) => BitConverter.Int32BitsToSingle( image.Read( at ) );
		return new( Read( 0x90 ), Read( 0x94 ), Read( 0x98 ), (int)Read( 0xa4 ), (int)Read( 0xa0 ), (int)Read( 0x9c ) );
	}

	/// <summary>Restore a visual without another smoothing step or a simulation tick.</summary>
	public static ScienceTourPresentation? Read( ScienceTourFlight flight )
		=> Owner( flight ) is { } image && flight.CurrentPose is { } current
			? Last( image ) ?? Sample( current, current, 0, null ) : null;

	/// <summary>Once per presentation, including catch-up frames. The original
	/// six fields and first-display flag already belong to the flight snapshot.</summary>
	public static ScienceTourPresentation? Draw( ScienceTourFlight flight, int elapsedMilliseconds )
	{
		if ( Owner( flight ) is not { } image || flight.PreviousPose is not { } previous ||
			flight.CurrentPose is not { } current ) return null;
		var result = Sample( previous, current, elapsedMilliseconds, Last( image ) );
		void Write( int offset, float value ) => image.Write( offset, BitConverter.SingleToInt32Bits( value ) );
		image.Write( 0x124, 0 );
		Write( 0x90, result.X );
		Write( 0x94, result.Y );
		Write( 0x98, result.Z );
		Write( 0x9c, result.Bank );
		Write( 0xa0, result.Pitch );
		Write( 0xa4, result.Heading );
		return result;
	}

	// 004dc860, called with 4096 at 00497385 and 00497795. This floating
	// render table is separate from movement's signed 1024-scale sine table.
	private static readonly float[] RenderSines = CreateRenderSines();
	private static float[] CreateRenderSines()
	{
		var values = new float[4096];
		for ( int i = 0; i < values.Length; i++ )
			values[i] = (float)Math.Sin( i / 4096d * MathF.Tau );
		return values;
	}

	internal static ReadOnlySpan<float> Sines => RenderSines;

	/// <summary>006b551c..006b5581, 004dab70 mode 14 ("ZXY"). Matrix
	/// rows 1..3 provide the X, Y, Z columns of a Godot Basis. Use row
	/// 4 for position in the park's local frame. No further Z inversion.</summary>
	public Matrix4x4 GodotMatrix()
	{
		static (double Cos, double Sin) Pair( float radians )
		{
			// FSTP single followed by FISTP nearest-even, independently for
			// phase and phase plus pi/2. Signed indices wrap modulo 4096.
			const float scale = 4096 * 0.15915493667125702f;
			static float Lookup( double angle ) => RenderSines[(int)Math.Round( (float)(angle * scale) ) & 4095];
			return (Lookup( (double)radians + MathF.PI / 2 ), Lookup( radians ));
		}
		var (cz, sz) = Pair( (float)(-Bank * (double)MathF.PI / 2048) );
		var (cx, sx) = Pair( (float)(-Pitch * (double)MathF.PI / 512) );
		var (cy, sy) = Pair( (float)((1 + (3072d - Heading) / 2048) * MathF.PI) );

		// 004da850, 004da5c0, 004da8f0 each write their results back to
		// binary32 before the next rotation. Translation remains unchanged.
		(float X, float Y, float Z) Rotate( float x, float y, float z )
		{
			(x, y) = ((float)(x * cz - y * sz), (float)(y * cz + x * sz));
			(y, z) = ((float)(y * cx - z * sx), (float)(z * cx + y * sx));
			(x, z) = ((float)(x * cy + z * sy), (float)(z * cy - x * sy));
			return (x, y, z);
		}
		var a = Rotate( 1, 0, 0 );
		var b = Rotate( 0, 1, 0 );
		var c = Rotate( 0, 0, 1 );
		return new( a.X, a.Y, -a.Z, 0, b.X, b.Y, -b.Z, 0, -c.X, -c.Y, c.Z, 0, X, Y, -Z, 1 );
	}
}
