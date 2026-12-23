namespace OpenTP.Simulation.Finance;

/// <summary>Text and colour of the balance label, UI_RefreshBalanceLabel (Game.exe:0054af60).</summary>
public static class MoneyDisplayCore
{
	// Byte triplets at 009bb558, stride 4: red for an empty account up to white at 5000.
	private static readonly uint[] Colours =
		[0xff0000, 0xfa5a00, 0xffaf00, 0xffc800, 0xffff96, 0xffffff];

	/// <summary>Alpha of the black label shadow (FUN_0084a6bb(0, 0, 0, 0xbe, 1)).</summary>
	public const byte ShadowAlpha = 0xbe;

	/// <summary>Formats "$ %d" (009bbbb4) or "-$ %d" (009bbbc0) with the absolute value.</summary>
	public static string Format( int balance )
	{
		int sign = balance >> 31;
		int magnitude = unchecked((balance ^ sign) - sign);
		return (balance < 0 ? "-$ " : "$ ") + magnitude.ToString( System.Globalization.CultureInfo.InvariantCulture );
	}

	/// <summary>(balance + 999) / 1000 with C division, clamped to 0..5.</summary>
	public static int ColourLevel( int balance )
		=> Math.Clamp( unchecked(balance + 999) / 1000, 0, Colours.Length - 1 );

	/// <summary>0xRRGGBB text colour for the balance.</summary>
	public static uint Colour( int balance ) => Colours[ColourLevel( balance )];
}
