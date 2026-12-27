using System.Numerics;

namespace OpenTP.Simulation.Visitors;

/// <summary>Inc coaster +0x114. Samples are native world positions with Y up, in track order.</summary>
public static class CoasterSpeed
{
	/// <summary>0046df9f..0046dff8 and the overrides in 0046d1d0. The floor is fWinchSpeed (+44).</summary>
	public sealed record Rules( float PerHeight, float Uphill, float Downhill, float WinchSpeed,
		float MaxAtMinimum, float MaxAtMaximum, bool Trough, float Friction );

	/// <summary>0047e550..0047e572. Keep the binary32 constant in the extended-precision expression.</summary>
	public static float Limit( Rules rules, int setting )
	{
		double fraction = (uint)setting * (double)0.01f;
		return (float)(rules.MaxAtMinimum * (1 - fraction) + rules.MaxAtMaximum * fraction);
	}

	public static float Measure( IReadOnlyList<Vector3> samples, Rules rules, int setting )
	{
		float limit = Limit( rules, setting );
		float speed = rules.WinchSpeed, maximum = 0;
		// 0047e5cd..0047e62b and 0047e83e..0047e869 exclude sample zero and the last
		// sample as origins. The final segment still uses the last Y as its destination.
		for ( int i = 1; i < samples.Count - 1; i++ )
		{
			var here = samples[i];
			var next = samples[i + 1];
			double drop = (double)here.Y - next.Y;
			// 0047e6fd..0047e745 keeps the first clamp in the FPU for the friction branch.
			double value = Math.Max( speed + drop * rules.PerHeight * (drop < 0 ? rules.Uphill : rules.Downhill),
				rules.WinchSpeed );
			if ( rules.Trough )
			{
				// 0046d817..0046d838, 0047e666..0047e6b7. A trough sets sample bit 8
				// on ascents steeper than the binary32 value at 0093ad14.
				double dx = (double)next.X - here.X;
				float dy = next.Y - here.Y, dz = next.Z - here.Z;
				double length = Math.Sqrt( (double)dz * dz + (double)dy * dy + dx * dx );
				if ( dy / length > 0.01745f ) value *= rules.Friction;
			}
			// 0047e747..0047e7b4 rounds the running speed at every sample.
			speed = Math.Min( limit, Math.Max( rules.WinchSpeed, (float)value ) );
			maximum = Math.Max( maximum, speed ); // 0047e815..0047e828 → 00480abd
		}
		return maximum;
	}
}
