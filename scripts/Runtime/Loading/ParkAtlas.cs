using System;

/// <summary>Theme Park Inc's fifteen ATM destinations, in the executable's slot order.</summary>
internal static class ParkAtlas
{
	internal static readonly string[] Parks = ["science", "water", "arabian"];

	// Game.exe 005bd240: the three pick jump tables map mask bits to slot
	// offsets. The numbered roots of atm.MD2 use the corresponding bit order.
	internal static readonly string[] MeshRoots =
	[
		"an04", "an05", "an03", "an01", "an02",
		"iw05", "iw02", "iw03", "iw04", "iw01",
		"ns03", "ns01", "ns05", "ns04", "ns02",
	];

	// Game.exe 0074beaf opens slot 14 at initialization. 0074c206 indexes
	// 009e907c by the incremented mission number and opens the returned slot.
	private static readonly int[] ZoneOpenedByMission =
		[-1, 13, 10, 8, 7, 1, 2, 0, -1, 12, 11, -1, 6, 5, 9, -1, 4, 3, -1];

	internal static int FirstZone( int park ) => (2 - park) * 5;
	internal static int ParkIndexOfZone( int zone ) => 2 - zone / 5;
	internal static string ParkOfZone( int zone ) => Parks[ParkIndexOfZone( zone )];
	internal static bool IsValidZone( int zone ) => (uint)zone < MeshRoots.Length;
	internal static bool IsEntrance( int zone ) => zone is 2 or 8 or 14;
	internal static int UnlockStep( int zone ) => zone == 14 ? 0 : Array.IndexOf( ZoneOpenedByMission, zone );
	internal static bool IsOpen( int zone, int missionsDone )
		{
		if ( !IsValidZone( zone ) ) return false;
		int step = UnlockStep( zone );
		return step >= 0 && step <= missionsDone;
	}

	// 0093dc4c, indexed by the native view order Science, Water, Arabian.
	internal static float Heading( int park ) => park * 2.093f;
	internal static string ParkName( int park ) => UiText.Line( 510 - park * 5 );

	internal static bool HasPark( string park )
		=> Array.Exists( Parks, name => name.Equals( park, StringComparison.OrdinalIgnoreCase ) );
}
