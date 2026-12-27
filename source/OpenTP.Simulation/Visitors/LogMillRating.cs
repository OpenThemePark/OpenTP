using System;
using System.Collections.Generic;
using System.Numerics;

namespace OpenTP.Simulation.Visitors;

/// <summary>Inc Log Mill, operating on the sampled circuit (+9c, stride 0x38).
/// Positions are in native X,Y,Z order, Y up, step +ac = 3. Caller supplies
/// unbanked samples, not pylons. An empty list denotes a missing circuit.</summary>
public static class LogMillRating
{
	public static int Excitement( IReadOnlyList<Vector3> samples, int setting = 60 )
	{
		// 005e3e7e..005e3ec8: absent handle returns zero. 00480b20 supplies
		// the circuit's +104 excitement in the third argument.
		if ( samples.Count == 0 ) return 0;
		return (int)(50.0 + 0.5 * RawExcitement( samples, setting ));
	}

	internal static float RawExcitement( IReadOnlyList<Vector3> samples, int setting )
	{
		// 0046df10 defaults and science/rides/logmill.wad/coaster.sam overrides
		// (0046d1d0). 0047e520 interpolates +4c/+50; 00476d1d starts at 60.
		double fraction = setting * (double)0.01f;
		float cap = (float)(6 * (1 - fraction) + 130 * fraction);
		const float winch = 5f;
		float speed = winch;
		float current = 1f, peak = 0f; // 004803a0: a19220, a19204

		// 0047e5c0..0047e86f skips both endpoints. Keep intermediates wider
		// than float until the x87 stores to the sample or accumulator.
		for ( int i = 1; i < samples.Count - 1; i++ )
		{
			var before = samples[i - 1];
			var point = samples[i];
			var after = samples[i + 1];
			double dx = (double)after.X - point.X;
			float dy = after.Y - point.Y, dz = after.Z - point.Z;

			// 0047e685..0047e7ae: bSpecialIsTrough updates flag 8 from
			// the outgoing slope. Only a climb above the threshold incurs drag.
			double length = Math.Sqrt( (double)dz * dz + (double)dy * dy + dx * dx );
			double nextSpeed = Math.Max( winch, speed + ((double)point.Y - after.Y) * 0.6f );
			if ( length > 0 && dy / length > 0.01745f ) nextSpeed *= 0.9f;
			speed = Math.Min( cap, Math.Max( winch, (float)nextSpeed ) );

			// 0047e6b9..0047e6fa and 0047e7ae..0047e805: signed curvature
			// is the negative second difference divided by the sample step.
			float kx = (float)(-(((double)before.X - point.X) + dx) / 3);
			float ky = (float)(-((before.Y - point.Y) + (double)dy) / 3);
			float kz = (float)(-((before.Z - point.Z) + (double)dz) / 3);
			float x = (float)((double)speed * kx * 0.1f);
			float y = (float)((double)speed * ky * 0.1f);
			float z = (float)((double)speed * kz * 0.1f);

			// 004806d9..00480825, bank = 0: +338 and +344 are both 1.
			// Preserve the rounded gross score before subtracting |Gx|.
			float gross = (float)((double)Math.Abs( y ) + Math.Abs( z ) + Math.Abs( x ) + (double)speed * 0.1f);
			double contribution = Math.Max( 0.0, gross - (double)Math.Abs( x ) );
			current = (float)(0.5 * current + contribution);
			peak = Math.Max( peak, current );
		}

		// 004809d6..00480a2c writes the capped value at circuit +104.
		return (float)Math.Clamp( (double)1.7f * peak + 0.5 * current, 0.0, 100.0 );
	}
}
