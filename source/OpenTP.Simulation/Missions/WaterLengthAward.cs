namespace OpenTP.Simulation.Missions;

/// <summary>Game.exe 005b6fa0 and 00606d6b..00606d8b. Longest water circuit in the current park.</summary>
public readonly record struct WaterLengthAward( int Length, ushort EntityId )
{
	public const int Index = 7;
	public const int StandardTarget = 50; // levels/Standard.sam, ParkAward.WaterLength

	/// <summary>00606d79..00606d7f compares signed lengths. Campaign ownership is handled separately.</summary>
	public bool Meets( int target = StandardTarget ) => Length >= target;

	/// <summary>Fields read by 005b6fe6..005b703a, in park entity order.</summary>
	/// <param name="EntityId">Nonzero park entity ID, distinct from the SAM object ID.</param>
	/// <param name="EntityType">Entity +0x02.</param>
	/// <param name="Field7C">Entity +0x7c. 005e3c20 rejects zero.</param>
	/// <param name="Category">Config +0x600. Rides are category zero.</param>
	/// <param name="WhichTrackType">Config +0x14c, Bumper.WhichTrackType.</param>
	/// <param name="SectionTypes">One entry per node of the resolved ride's +0xbc chain (next +0x24).
	/// A stale handle at entity +0x30 yields null. A valid empty chain yields an empty list.</param>
	public readonly record struct Track( ushort EntityId, byte EntityType, int Field7C, int Category,
		int WhichTrackType, IReadOnlyList<int>? SectionTypes );

	public static WaterLengthAward Evaluate( IEnumerable<Track> tracks )
	{
		WaterLengthAward best = default;
		foreach ( var track in tracks )
		{
			if ( track.EntityType != 3 || track.Field7C == 0 || track.Category != 0 || track.WhichTrackType != 2 )
				continue;

			// 00694530 visits the chain twice for kart straight runs. Every node increments
			// EBX (006945e6), then 0069462e..37 returns EBX / 2. Invalid handles return zero.
			int length = track.SectionTypes?.Count ?? 0;
			// 005b7042..53 retains the first eligible entity, even when its length is zero.
			if ( best.EntityId == 0 || length > best.Length )
				best = new( length, track.EntityId );
		}
		return best;
	}
}
