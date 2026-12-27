using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Rides;

/// <summary>Arabian 3150, BumperType -4. The editor supplies one low tile per
/// flat 2x2 piece, starting with the two station pieces. This covers the closed
/// route and the grid only. The park still checks land, occupancy and payment.</summary>
public sealed class NativeScarabTrack
{
	public const int VehicleType = -4;
	public const int GridSize = 8; // template 009d7570 +64, independent of the current ride capacity
	public NativeKartTrack Track { get; }
	public KartTrackStats Statistics { get; }
	public IReadOnlyList<NativeKartTrack.Buoy> Buoys { get; }
	public NativeKartTrack.Buoy FirstTarget => Track.FirstTarget;

	/// <summary>00663e22..32, 00664103..13. Only a complete supported route is
	/// returned. BUMP 5 reads the result of the closure check at ride +34.</summary>
	public static NativeScarabTrack? TraceOrdered( NativeKartTrack.Station station, IReadOnlyList<NativeCell> path )
		=> NativeKartTrack.TraceOrdered( station, VehicleType, path ) is { } track ? new( track ) : null;

	public static NativeScarabTrack? Trace( NativeKartTrack.Station station, IEnumerable<NativeKartTrack.Cell> cells )
		=> NativeKartTrack.Trace( station, VehicleType, cells ) is { } track ? new( track ) : null;

	/// <summary>Attach the starting grid to the editor's already validated route.</summary>
	public NativeScarabTrack( NativeKartTrack track )
	{
		if ( track.Type != VehicleType ) throw new ArgumentException( "Expected a kart circuit.", nameof( track ) );
		Track = track;
		Statistics = KartTrackStats.Measure( track.Sections.Select( s => s.Type ).ToArray() );
		var buoys = new List<NativeKartTrack.Buoy>( GridSize + 1 + track.Buoys.Count );
		var station = track.Platform;
		// 006954ba..00695650. Rotation codes 0,5,6,1 from 00669b09..00669b68
		// swap the axes and then negate X and/or Y. The last case is a reflection.
		for ( int i = 0; i < GridSize; ++i )
		{
			int a = (GridSize - i - 2) * 1024, b = (i & 1) == 0 ? 1024 : -1024;
			var (dx, dy) = station.Rotation switch
			{
				0 => (a, b),
				90 => (b, -a),
				180 => (-a, -b),
				270 => (b, a),
				_ => throw new ArgumentOutOfRangeException( nameof( track ) )
			};
			buoys.Add( new( 3, new( station.Spawn.X + dx, station.Spawn.Y + dy ) ) );
		}
		buoys.Add( station.Start );
		buoys.AddRange( track.Buoys );
		Buoys = buoys.AsReadOnly();
	}
}
