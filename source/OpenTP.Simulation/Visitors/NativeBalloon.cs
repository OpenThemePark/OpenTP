namespace OpenTP.Simulation.Visitors;

/// <summary>Inc balloon held by a visitor. The script handle belongs to the renderer.</summary>
public readonly record struct NativeBalloon( int Colour, int Life )
{
	// 005db569 sets mQualityOfGoods to 50. 00690370 uses the four
	// animations in Spr_bl.esp. 006130de..00613116 clamps the duration.
	public static NativeBalloon Issue( uint draw, byte quality = 50 )
		=> new( (int)((draw >> 2) % 4), Math.Clamp( quality * 255 / 100, 25, 255 ) );

	// 0060b0dc..0060b14e. Table 009cfb44 contains 20 vectors with
	// zero horizontal components. Its last entry repeats the zero height.
	public static float Height( int person, int phase, float dx, float dz )
	{
		int i = ((person & 0xffff) + phase) % 20;
		int step = i <= 10 ? i : i == 19 ? 0 : 20 - i;
		return 1f - (Math.Abs( dx ) + Math.Abs( dz )) / 0.5f + 1.5f * (step * 0.02f);
	}
}
