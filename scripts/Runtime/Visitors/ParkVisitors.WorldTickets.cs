using OpenTP.Simulation.Missions;
using OpenTP.Simulation.World;
using OpenTP.Simulation.Visitors;

public sealed partial class ParkVisitors
{
	internal WorldTicketScan WorldTicketSurvey( WorldGlobalTargets? targets,
		WorldSecurityEffect? guard, WorldSecurityEffect? camera, WorldLandSurface? ground )
	{
		// 004cd7f0 and 004cd720 use the same tile predicates as Inc.
		// Reuse the footprint projection, never the Inc guard or camera constants.
		var tiles = SurveyTiles( null, out _ );
		int flags = targets?.AreaFlag( ParkAwardRules.Measure( tiles, 0 ).CoveredCells ) ?? 0;
		var security = new ParkSecurity();
		foreach ( var employee in Employees )
		{
			if ( employee.Job != NativeStaffJob.Guard ) continue;
			var at = employee.Walker.Position;
			guard?.Apply( security, new NativeCell( (byte)(at.X >> 16), (byte)(at.Y >> 16) ) );
		}
		foreach ( var (root, info, anchor, _) in _level.Placed() )
		{
			if ( info.Usage.ProvidesSecurity ) camera?.Apply( security, Native( anchor ) );
			if ( targets == null || info.Bumper == null ) continue;
			int track = info.Bumper.WhichTrackType;
			if ( track == 3 && _level.TrainOf( root ) is { } train )
				flags |= targets.TrackFlags( info.WhichUiType, track, train.GetMeta( "track_height", 0f ).AsSingle() );
			// A placed station is not a circuit. World construction has to supply
			// the same complete section list as the existing Inc circuit adapter.
			else if ( track is 1 or 2 && _level.KartTrackOf( root ) is { } circuit )
				flags |= targets.TrackFlags( info.WhichUiType, track, excitement: RideAt( root )?.Excitement,
					sections: circuit.Sections.Count );
		}
		// 004cd720 reads World ground types. The Inc walker map maps some
		// blocked terrain to type 5 and would count unreachable cells.
		var coverage = ground?.MeasureSecurity( security ) ?? default;
		int percent = guard.HasValue && camera.HasValue ? coverage.EffectPercent : 0;
#if DEBUG
		if ( System.Environment.GetEnvironmentVariable( "OPENTPI_TRACE_WORLD_TICKETS" ) == "1" )
			Godot.GD.Print( $"[World survey] eligible={coverage.Eligible} protected={coverage.Protected} security={percent} area={ParkAwardRules.Measure( tiles, 0 ).CoveredCells} guard={guard} camera={camera}" );
#endif
		return new( flags, percent );
	}
}
