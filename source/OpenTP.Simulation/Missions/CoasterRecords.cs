namespace OpenTP.Simulation.Missions;

/// <summary>Inc 005b7210 and 005b7380, with the zero object filter supplied by 00606be0.</summary>
public readonly record struct CoasterRecords( int Height, int Speed )
{
	/// <summary>ParkAward.CoasterHeight and ParkAward.CoasterSpeed (00a028bc/c0).</summary>
	public bool EarnsHeight => Height >= 110;
	public bool EarnsSpeed => Speed >= 100;

	/// <summary>Entity +2, config +14c, entity +7c/+3f/+40 and track +110/+114.</summary>
	public readonly record struct Track( int EntityType, int WhichTrackType, bool CanLoad,
		bool Edited, bool BeenAroundAtLeastAMonth, float Height, float Speed );

	public static CoasterRecords Evaluate( IEnumerable<Track> tracks )
	{
		int height = 0, speed = 0;
		bool found = false;
		foreach ( var track in tracks )
		{
			// 005e80d0, 005e3c20, 005b7284..005b7290 and 005b73f4..005b7400.
			if ( track.EntityType != 3 || track.WhichTrackType != 3 || !track.CanLoad ||
				!track.Edited || !track.BeenAroundAtLeastAMonth ) continue;
			// 005b72b3..005b72e4 and 005b7423..005b7454 compare each previous
			// unsigned integer against the float, then truncate only if replacing it.
			if ( !found || (double)(uint)height < track.Height ) height = (int)track.Height;
			if ( !found || (double)(uint)speed < track.Speed ) speed = (int)track.Speed;
			found = true;
		}
		return new( height, speed );
	}
}
