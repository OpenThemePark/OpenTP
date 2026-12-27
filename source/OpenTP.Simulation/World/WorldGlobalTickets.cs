using OpenTP.Simulation.Missions;

namespace OpenTP.Simulation.World;

/// <summary>tp.exe 004d4e50 reads 007857ac, b0, b4 and bc. The loaded
/// MinCellsOwned value at b8 is skipped even for the area award.</summary>
public sealed record WorldGlobalTargets( int CoasterHeight, int GokartExcitement, int WaterLength, int MinCellsCovered )
{
	// 004cc920, 004cc3b0, 004cc6f0. Receive only placed attractions.
	// No age, edit, open, occupancy or purchase-price test in these scans.
	public int TrackFlags( int whichUiType, int whichTrackType, float? height = null,
		int? excitement = null, int? sections = null ) => whichTrackType switch
	{
		// 0043c686..0043c699 -> 0043e093 (+110) -> 004cc9e4, truncate before comparing.
		3 when height is float peak && (int)peak > CoasterHeight => 1,
		1 when whichUiType == 0 && excitement > GokartExcitement => 2,
		// 00545310 traverses the list twice and returns the node count divided by two.
		2 when whichUiType == 0 && sections > WaterLength => 4,
		_ => 0
	};

	public int AreaFlag( int cells ) => cells > MinCellsCovered ? 8 : 0;
}

/// <summary>Guard and camera use the same clipped square and signed short
/// Manhattan falloff as Inc, but with fixed World RegionFX data (004d8480).</summary>
public readonly record struct WorldSecurityEffect( byte Radius, short Strength )
{
	public void Apply( ParkSecurity map, NativeCell cell ) => map.Spread( cell, Radius, Strength );
}

/// <summary>004d4a00 evaluates all groups on one scan. 005af940 writes one
/// flag per profile. Its record transfer to another theme does not pay again.</summary>
public readonly record struct WorldTicketScan( int Global, int SecurityPercent )
{
	public WorldTicketBook Award( WorldTicketBook book, string park, int local )
	{
		if ( park is not ("jungle" or "hallow" or "fantasy" or "space") ) return book;
		var next = book.Award( park, local );
		int global = next.Global | (Global & 15);
		// 004d4a66..004d4a84: only secret 0. Keep imported bit 1 unchanged.
		int secret = next.Secret | (SecurityPercent == 100 ? 1 : 0);
		return next.Global == global && next.Secret == secret ? next : next with { Global = global, Secret = secret };
	}
}
