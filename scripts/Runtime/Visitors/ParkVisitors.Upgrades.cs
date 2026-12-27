using Godot;
using OpenTP.Simulation.Visitors;
using System.Linq;

public sealed partial class ParkVisitors
{
	private static NativeRideUpgrade.Tier[] Tiers( TpiObjectInfo info )
		=> info.Upgrades.Select( u => new NativeRideUpgrade.Tier( u.CostOfUpgrade, u.DurationOfUpgrade,
			u.InitSpeed, u.InitCapacity, u.InitDuration ) ).ToArray();

	private static NativeRideUpgrade.Limits Limits( TpiObjectInfo info )
		=> new( info.Usage.MinCapacity, info.Usage.MaxCapacity, info.Usage.MinDuration, info.Usage.MaxDuration );

	// Research grants a catalogue level. Each placed attraction still needs its own
	// work order and its own mechanic (Inc 00594ebe, 005e3600, 005da175).
	// World: 004af4ce, 004e0050, 004da3e8, 004df8f0. The same strict price
	// comparison precedes the request. Payment follows the level increment.
	internal int? UpgradeCost( Node3D root, TpiObjectInfo info )
	{
		if ( (_level.IsWorldPark && _level.Staff?.WorldMechanics == null) || !info.IsChoosable || RideAt( root ) is not { } ride ||
			_level.GetRideStatus( root ) is not (RideStatus.Open or RideStatus.Closed) ||
			ride.MechanicRequested || (byte)ride.Life == 0 || ride.Script.Get( "VAR_WORN" ) != 0 ||
			ride.Script.Get( "VAR_BREAKSTAT" ) != 0 ||
			ride.Upgrade.Offer( Research.AvailableLevel( info ) ) is not int command )
			return null;
		return info.Upgrades.ElementAtOrDefault( -command )?.CostOfUpgrade;
	}

	internal void ToggleUpgrade( Node3D root, TpiObjectInfo info )
	{
		if ( RideAt( root ) is not { } ride ) return;
		if ( ride.Upgrade.Requested )
		{
			_visitors.CancelUpgrade( ride );
			_level.SetRideStatus( root, RideStatus.Closed );
			return;
		}
		if ( UpgradeCost( root, info ) != null && ride.RequestUpgrade( -(ride.Upgrade.Level + 1),
			Research.AvailableLevel( info ), info.IsChoosable, _finance.Balance ) )
			_level.SetRideStatus( root, RideStatus.Upgrading );
	}

	private void ApplyUpgradeSettings( Attraction attraction )
	{
		var ride = attraction.Ride;
		if ( ride.Upgrade.Level == 0 ) return;
		var info = _level.ObjectCatalog.Get( attraction.Root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata
			?? throw new System.IO.InvalidDataException( "No definition for upgraded ride." );
		var settings = CircuitSettings( attraction.Root, info, ride.Upgrade.Level );
		// Log Mill derives excitement from the track built in this park.
		if ( info.Id == 1180 && _level.CurrentLevel == "science" )
			settings = settings with { Excitement = ride.Settings.Excitement, InitDuration = 0 };
		ride.ApplyLevelSettings( settings );
	}

	public void Upgraded( NativeRide ride, NativeRideUpgrade.Completion work )
	{
		var attraction = _attractions.Values.Single( entry => entry.Ride == ride );
		_finance.Withdraw( work.Cost );
		ApplyUpgradeSettings( attraction );
		if ( work.Speed is int speed ) SetSpeed( attraction.Root, speed );
		// The train owns the passenger variables on rides with a built track.
		if ( attraction.Coaster != null )
		{
			if ( work.Capacity is int seats ) attraction.Script?.SetVar( "VAR_CAPACITY", seats );
			if ( work.Duration is int duration ) attraction.Script?.SetVar( "VAR_DURATION", duration );
		}
		bool ready = _level.CanToggleRide( attraction.Root, RideStatus.Closed ) &&
			(attraction.Coaster == null || _level.TrainOf( attraction.Root ) != null);
		_level.SetRideStatus( attraction.Root, ready ? RideStatus.Open : RideStatus.Closed );
	}
}
