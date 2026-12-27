namespace OpenTP.Simulation.Rides;

public sealed partial class NativeBumperWorld
{
	private const uint Masked = 0x200, EnteredFromNegative = 0x800000;

	// World tp.exe 0052ad45..0052adee and 0054b2f0. The ordered road, including
	// attachments, is reconstructed on load. The car's flags are already saved.
	public static void ConfigureTeleports( Ride ride, IEnumerable<int> starts )
	{
		if ( ride.Type != -4 || ride.Track is not { } track ) throw new ArgumentException( nameof( ride ) );
		var pieces = starts.ToHashSet();
		var sections = track.Sections;
		var gates = new Dictionary<Area, (bool AlongX, bool Exit)>();
		foreach ( int first in pieces )
		{
			if ( first < 2 || first >= sections.Count - 1 || pieces.Contains( first + 1 ) ||
				sections[first].Type is not (9 or 10) || sections[first].Type != sections[first + 1].Type ||
				sections[first].Direction != sections[first + 1].Direction )
				throw new ArgumentException( nameof( starts ) );
			for ( int i = first; i <= first + 1; i++ )
			{
				var area = ride.Path[ride.Path.Count - sections.Count + i].Area!;
				// The native counter only restarts after a section without an attachment.
				gates.Add( area, (sections[i].Type == 9, i != first || pieces.Contains( first - 2 )) );
			}
		}
		ride.Teleports = gates.Count == 0 ? null : gates;
	}

	// 00548c81..00548e24. The vehicle continues driving while both it and its
	// riders are invisible. Only pairwise collisions are skipped (00546d1e).
	private static void UpdateTeleport( Vehicle car )
	{
		if ( car.Area is not { } area ) return;
		if ( !car.Ride.Teleports!.TryGetValue( area, out var gate ) )
		{
			car.Flags &= ~Masked;
			return;
		}
		int d = gate.AlongX ? car.X - area.X : car.Y - area.Y;
		if ( !gate.Exit )
		{
			if ( car.HiddenByTeleport || d is <= -1200 or >= 1200 ) return;
			car.Flags = (d < 0 ? car.Flags | EnteredFromNegative : car.Flags & ~EnteredFromNegative) | Masked;
		}
		else if ( (car.Flags & EnteredFromNegative) != 0 ? d > 1200 : d < -1200 )
			car.Flags &= ~Masked;
	}
}
