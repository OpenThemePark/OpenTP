using System;

namespace OpenTP.Simulation.Visitors;

/// <summary>
/// The pace of a walking sprite. 0060b460 turns the ground covered in a turn into a speed and
/// 005d10f0 gives the sprite 62 / speed milliseconds for each frame, 250 at most.
/// </summary>
public static class NativeAnimation
{
	/// <param name="distance">Ground covered in the last turn, 65536 to a tile.</param>
	/// <param name="running">The run animation plays at half the walk's rate for the same ground.</param>
	public static int FrameMilliseconds( float distance, bool running )
	{
		var speed = distance * 3.829657e-05f * (running ? 1 : 2);
		return speed > 0 ? (int)Math.Min( 62f / speed, 250f ) : 250;
	}
}
