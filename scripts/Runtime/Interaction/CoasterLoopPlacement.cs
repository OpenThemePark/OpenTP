using Godot;
using System;

/// <summary>Inc prefab. Click the first support and return towards the previous one.</summary>
public static class CoasterLoopPlacement
{
	public const int MaxReach = 9;

	// 0048de20..0048de9f. Truncate the absolute coordinates after adding
	// the offset. Truncating the offset instead puts diagonal loops a tile off.
	public static Vector2I ReturnTile( Vector2I previous, Vector2I first )
	{
		var delta = previous - first;
		if ( delta == Vector2I.Zero ) return first;
		double span = Math.Sqrt( delta.LengthSquared() );
		return new( (int)(first.X + 4 * (delta.X / span)), (int)(first.Y + 4 * (delta.Y / span)) );
	}

	// Inc 0046fdc0..00470791. The unrotated standard head bisects the unit
	// legs in 3D. A straight or folded joint uses the exit (00470429).
	// 0046f5ae..0046f60c extracts both yaw and pitch from the outgoing tangent.
	public static Vector3 OrdinaryHeading( Vector3 previous, Vector3 here, Vector3 next )
	{
		var backward = (previous - here).Normalized();
		var ahead = (next - here).Normalized();
		if ( ahead == Vector3.Zero ) return -backward;
		if ( backward == Vector3.Zero ) return ahead;
		return backward.Dot( ahead ) is >= -.999f and <= .999f
			? (ahead - backward).Normalized() : ahead;
	}

	// 0046fdc0 computes a horizontal facing from the 3D rail markers, independently
	// of the vertical Bezier tangent. Return a direction in Godot coordinates.
	public static Vector3 Heading( Vector3 previous, Vector3 here, Vector3? next, bool entry, Vector3? earlier = null )
	{
		Vector3 direction;
		if ( next is { } following )
		{
			var u = (previous - here).Normalized();
			var v = (following - here).Normalized();
			// 0047027f..004705a6, default loop control +b0.
			direction = u.Dot( v ) is >= -.8f and <= .999f ? -(u + v) : entry ? v - u : u - v;
		}
		else
		{
			// An unfinished pair uses the unnormalized dot product (0046fe9a).
			direction = here - previous;
			if ( !entry && earlier is { } p && (previous - p).Dot( previous - here ) < -.8f )
				direction = -direction;
		}
		direction.Y = 0;
		return direction == Vector3.Zero ? Vector3.Forward : direction.Normalized();
	}

	// 0046e0cb and 00473f8f..00474223. Angle between the incoming
	// support (looking back) and the target. Loop controls have their own bounds.
	public static bool InReach( Vector2I before, Vector2I previous, Vector2I first, bool station )
	{
		var step = first - previous;
		if ( step.LengthSquared() is < 9 or > 81 ) return false;
		float angle = Mathf.RadToDeg( Mathf.Abs( ((Vector2)step).AngleTo( before - previous ) ) );
		return angle <= 174 && (!station || angle >= 120);
	}
}
