using System;

namespace OpenTP.Simulation.Visitors;

/// <summary>Game.exe:006adbd0: how a person bouncing on an attraction is drawn.</summary>
public static class NativeBounce
{
	/// <summary>The sprite sheet animation of a bouncing person (table 009cda94, id 14).</summary>
	public const int Animation = 12;

	private const int FrameMilliseconds = 500;

	/// <summary>
	/// The height: half a sine wave a bounce above the floor the script set, never below the
	/// node. A faster ride bounces quicker; 12 to 18 units high by person.
	/// </summary>
	/// <param name="speed">+0xc0 of the script context, the speed of the ride.</param>
	public static float Height( float node, float floor, int person, long milliseconds, int speed )
	{
		var phase = (int)(milliseconds * (double)(speed * 0.005f + 0.8)) % 1000;
		return Math.Max( node, floor + (person % 7 + 12) * MathF.Sin( phase * 0.003125f ) );
	}

	public static int Frame( long milliseconds ) => (int)(milliseconds / FrameMilliseconds);
}
