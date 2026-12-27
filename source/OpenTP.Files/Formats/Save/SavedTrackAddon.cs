namespace OpenTP;

/// <summary>World. A type 1 attachment is part of a particular circuit (tp.exe 00529fec).</summary>
public readonly record struct SavedTrackAddon( int TypeId, int Section )
{
	[System.Text.Json.Serialization.JsonIgnore]
	public int Length => TypeId switch { 1500 => 1, 1501 or 1502 or 2500 or 2501 or 2502 or 3500 or 3501 or 4500 or 4501 => 2, _ => 0 };

	// 005237b8..005238db: direction at the snapped tile selects the SAM
	// adjustment. 00528af7..00528ce1 rotates the shape. On a two-section
	// tunnel the selected tile can therefore be its second section.
	public static SavedTrackAddon AtCursor( int id, int index, int direction ) =>
		new( id, (id, direction) switch
		{
			(1501, 16 or 64) or (1502 or 3500 or 3501 or 4500 or 4501, 1 or 64) or (2500 or 2501 or 2502, 1) => index - 1,
			_ => index
		} );

	private static bool Pair( int parent, int id ) =>
		(parent, id) is (1150, 1500 or 1501) or (1160, 1502) or (2150, 2500 or 2501) or (2160, 2502) or
			(3150, 3500) or (3160, 3501) or (4150, 4500 or 4501);

	public static bool Supports( string level, int parent, int id ) =>
		Pair( parent, id ) && (level.ToLowerInvariant(), parent) is
			("jungle", 1150 or 1160) or ("hallow", 2150 or 2160) or ("space", 3150 or 3160) or ("fantasy", 4150);

	public bool Fits( int parent, IReadOnlyList<SavedTile> route, IEnumerable<SavedTrackAddon> others )
	{
		if ( !Pair( parent, TypeId ) ||
			Section < 2 || Section > route.Count - Length ) return false;
		foreach ( var other in others )
			if ( other.Section < Section + Length && Section < other.Section + other.Length ) return false;
		// 0052ad34..0052ada6: ordinary straight cells, never the station or a corner.
		int dx = route[Section].X - route[Section - 1].X;
		int dy = route[Section].Y - route[Section - 1].Y;
		if ( (dx, dy) is not ((0, -2 or 2) or (-2 or 2, 0)) ) return false;
		for ( int i = Section; i < Section + Length; i++ )
		{
			var next = route[(i + 1) % route.Count];
			if ( next.X - route[i].X != dx || next.Y - route[i].Y != dy ) return false;
		}
		return true;
	}

	internal static bool Valid( string level, SavedObject ride )
	{
		if ( ride.TrackAddons == null ) return true;
		if ( ride.Circuit is not { Count: >= 3 and <= 1025 } path || ride.TrackAddons.Count is 0 ||
			ride.TrackAddons.Count > path.Count - 2 ) return false;
		var used = new List<SavedTrackAddon>();
		foreach ( var item in ride.TrackAddons )
		{
			if ( !Supports( level, ride.TypeId, item.TypeId ) || !item.Fits( ride.TypeId, path, used ) ) return false;
			used.Add( item );
		}
		return true;
	}
}
