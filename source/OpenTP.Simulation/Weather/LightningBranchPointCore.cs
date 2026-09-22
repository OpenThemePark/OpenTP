using System.Numerics;

namespace OpenTP.Simulation.Weather;

/// <summary>Exact visual branch-point generator at Game.exe:006eb8b0-006ebc24.</summary>
public static class LightningBranchPointCore
{
	private const uint VisualRandomMultiplier = 0x0013d573u;
	private const uint VisualRandomIncrement = 0x000e0423u;
	private const float SignedRemainderScale = 0.00012207031f;

	/// <summary>
	/// Generates one renderer-only lightning branch point and advances the shared
	/// visual state exactly five times. The parameter order matches 006eb8b0.
	/// </summary>
	public static WeatherVector3 Generate(
		WeatherVector3 param2,
		WeatherVector3 param3,
		float scaleAt3310,
		ref uint visualSeedAtA198 )
	{
		float midpointX = (param2.X + param3.X) * 0.5f;
		float midpointY = (param2.Y + param3.Y) * 0.5f;
		float midpointZ = (param3.Z + param2.Z) * 0.5f;
		float deltaX = param3.X - param2.X;
		float deltaY = param3.Y - param2.Y;
		float deltaZ = param3.Z - param2.Z;
		float midpointLengthSquared = midpointX * midpointX + midpointY * midpointY + midpointZ * midpointZ;

		float firstRandom = SignedRemainder( NextVisualRandom( ref visualSeedAtA198 ) );
		float offsetScale = firstRandom * firstRandom * SignedRemainder( NextVisualRandom( ref visualSeedAtA198 ) );
		if ( (NextVisualRandom( ref visualSeedAtA198 ) & 1) != 0 )
			offsetScale = -offsetScale;

		_ = NextVisualRandom( ref visualSeedAtA198 );
		int axis = SignedRemainderInt( NextVisualRandom( ref visualSeedAtA198 ), 3 );

		float perpendicularX = midpointX;
		float perpendicularY = midpointY;
		float perpendicularZ = midpointZ;
		if ( axis == 0 )
		{
			if ( deltaX != 0.0f )
				perpendicularX = midpointX - midpointLengthSquared / deltaX;
			else if ( deltaY == 0.0f )
				perpendicularZ = midpointZ - midpointLengthSquared / deltaZ;
			else
				perpendicularY = midpointY - midpointLengthSquared / deltaY;
		}
		else if ( axis == 1 )
		{
			if ( deltaY == 0.0f )
			{
				if ( deltaZ != 0.0f )
					perpendicularZ = midpointZ - midpointLengthSquared / deltaZ;
				else
					perpendicularX = midpointX - midpointLengthSquared / deltaX;
			}
			else
				perpendicularY = midpointY - midpointLengthSquared / deltaY;
		}
		else if ( deltaZ != 0.0f )
			perpendicularZ = midpointZ - midpointLengthSquared / deltaZ;
		else if ( deltaX != 0.0f )
			perpendicularX = midpointX - midpointLengthSquared / deltaX;
		else
			perpendicularY = midpointY - midpointLengthSquared / deltaY;

		float crossX = perpendicularZ * deltaY - perpendicularY * deltaZ;
		float crossY = perpendicularX * deltaZ - perpendicularZ * deltaX;
		float crossZ = perpendicularY * deltaX - perpendicularX * deltaY;
		float alongScale = (MathF.Sqrt( deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ ) * scaleAt3310 * offsetScale) /
			MathF.Sqrt( perpendicularX * perpendicularX + perpendicularY * perpendicularY + perpendicularZ * perpendicularZ );
		float crossScale = 0.0f / MathF.Sqrt( crossZ * crossZ + crossY * crossY + crossX * crossX );

		return new WeatherVector3(
			alongScale * perpendicularX + crossScale * crossX + midpointX,
			alongScale * perpendicularY + crossScale * crossY + midpointY,
			alongScale * perpendicularZ + crossScale * crossZ + midpointZ );
	}

	public static uint NextVisualRandom( ref uint state )
	{
		uint lowProduct = unchecked(state * VisualRandomMultiplier);
		state = BitOperations.RotateLeft( unchecked(BitOperations.RotateLeft( lowProduct, 3 ) + VisualRandomIncrement), 4 );
		return state;
	}

	private static float SignedRemainder( uint random ) => SignedRemainderInt( random, 0x1fff ) * SignedRemainderScale;

	private static int SignedRemainderInt( uint random, int divisor ) => unchecked((int)random) % divisor;
}
