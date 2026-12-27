using Godot;
using System;

/// <summary>Inc 0049b24e..0049b654. Head sheets contain seven elevations of eight views.</summary>
public static class RiderView
{
	public readonly record struct Seat( Basis Axes, uint Flags );
	private readonly record struct View( Vector3 Eye, Vector3 X, Vector3 Y );
	private static readonly View[] Views = Directions();

	private static View[] Directions()
	{
		// 00497380 builds the grid incrementally using the 4096-entry render sine table.
		static float Sin( double radians )
		{
			int i = (int)Math.Round( radians * 4096 / Math.Tau ) & 4095;
			return (float)Math.Sin( i / 4096d * MathF.Tau );
		}
		static Vector3 Pitch( Vector3 v, double angle )
		{
			float s = Sin( angle ), c = Sin( angle + Math.PI / 2 );
			return new( v.X, v.Y * c - v.Z * s, v.Y * s + v.Z * c );
		}
		static Vector3 Yaw( Vector3 v, double angle )
		{
			float s = Sin( angle ), c = Sin( angle + Math.PI / 2 );
			return new( v.X * c + v.Z * s, v.Y, v.Z * c - v.X * s );
		}
		var views = new View[56];
		var d = Vector3.Up;
		for ( int row = 0; row < 7; ++row )
		{
			for ( int col = 0; col < 8; ++col )
			{
				var up = Yaw( Pitch( Vector3.Forward, row * Math.PI / 6 ), -col * Math.PI / 4 );
				var right = up.Cross( d );
				views[8 * row + col] = new( d, right, d.Cross( right ) );
				d = Yaw( d, -Math.PI / 4 );
			}
			d = Pitch( d, Math.PI / 6 );
		}
		return views;
	}

	public static int Frame( Vector3 eyeInSeat, uint flags )
	{
		if ( (flags & 0x8000) != 0 ) return -1;
		// Restore native +Z. Flag 0x400 reverses the horizontal direction.
		var eye = eyeInSeat * ((flags & 0x400) == 0 ? new Vector3( 1, 1, -1 ) : new Vector3( -1, 1, 1 ));
		int best = 0;
		float score = float.NegativeInfinity;
		for ( int i = 0; i < Views.Length; ++i )
		{
			float current = eye.Dot( Views[i].Eye );
			if ( current <= score ) continue;
			score = current;
			best = i;
		}
		return best < 8 ? 0 : best >= 48 ? 48 : best;
	}

	public static float Roll( int frame, Vector3 upInSeat )
	{
		var up = upInSeat with { Z = -upInSeat.Z };
		var view = Views[frame];
		return QuantizedRoll( Mathf.Atan2( -up.Dot( view.X ), up.Dot( view.Y ) ) / Mathf.Tau );
	}

	// 006fb8c0 -> 00707490. Quantize towards zero, then rotate the quad about its
	// own centre. Counter-rotate the offset so the Sprite3D origin stays at the marker.
	public static float QuantizedRoll( float turns ) => (int)(turns * 256) * (Mathf.Tau / 256);

	public static Vector2 Offset( int x, int y, int width, int height, float roll )
	{
		var half = new Vector2( width, height ) * .5f;
		var centre = new Vector2( x + half.X, -y - half.Y );
		return centre.Rotated( -roll ) - half;
	}
}
