namespace OpenTP;

/// <summary>Converts a catalogue design to the map axes, relative to the station's anchor.</summary>
public static class CoasterPlacement
{
	// Inc 00490322..004903a5 rotates (column,row) around the object. Map cells are (row,column).
	// OriginX/Y address the .cos footprint grid and do not offset the pylon coordinates.
	public static CosCell ToMap( CosCell cell, int angle )
	{
		var (row, column) = angle switch
		{
			0 => (cell.Y, cell.X),
			90 => (-cell.X, cell.Y),
			180 => (-cell.Y, -cell.X),
			270 => (cell.X, -cell.Y),
			_ => throw new ArgumentOutOfRangeException( nameof( angle ) ),
		};
		return cell with { X = row, Y = column };
	}

	// 0049069a..004906b7 adds the station angle to the saved yaw before storing a single.
	public static CosPylon ToMap( CosPylon pylon, int angle ) => pylon with
	{
		Cell = ToMap( pylon.Cell, angle ),
		ValueE0 = TurnYaw( pylon.ValueE0, angle ),
	};

	private static float TurnYaw( float yaw, int angle )
	{
		if ( angle == 0 ) return yaw + 0f; // x87 adds positive zero even for -0 in the file.
		double sum = yaw + (double)MathF.PI * angle / 180;
		// In the x87 product the stored double 1/180 is just above the exact fraction.
		// Retain the positive residual for halfway cases and for exact cancellation
		// of +/- pi or pi/2 (0049069a, stored single 0x248a4000 for a quarter turn).
		return sum == 0 ? BitConverter.Int32BitsToSingle( 0x248a4000 ) * (angle / 90)
			: (float)Math.BitIncrement( sum );
	}

	/// <summary>Pre-station saves wrote the entire, unturned file list. Never infer a
	/// design from a similar footprint or from an edited or hand-built track.</summary>
	public static bool MatchesLegacyDesign( SavedTrack track, IReadOnlyList<CosPylon> design )
	{
		if ( track.StationStart != null || track.Edited || !track.Closed ||
			design.Count == 0 || track.Pylons.Count != design.Count ) return false;
		for ( int i = 0; i < design.Count; i++ )
		{
			var saved = track.Pylons[i];
			var p = design[i];
			int loop = (p.Flags & 0xC0) switch { 0xC0 => 1, 0x40 => 2, _ => 0 };
			if ( saved.X != p.Cell.X || saved.Y != p.Cell.Y || saved.Level != p.Kind ||
				saved.Loop != loop || saved.Yaw != p.ValueE0 || saved.Loft != p.ValueE8 ||
				saved.Pitch != p.ValueDC || saved.Bank != p.ValueD8 ) return false;
		}
		return true;
	}
}
