using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;

// The attractions as the visitors see them: queue tiles on the native map, and the variables
// of each script. Only rides whose passengers the script machine handles are offered.
public sealed partial class ParkVisitors
{
	private sealed class Script( GodotRideVM vm ) : INativeRideScript
	{
		public int Get( string name ) => vm.GetVarByName( name );

		public void Set( string name, int value ) => vm.SetVar( name, value );
	}

	private sealed class Attraction( NativeRide ride, Node3D root )
	{
		public readonly NativeRide Ride = ride;
		public readonly Node3D Root = root;
		public NativeCell[] Tiles = [];
		public NativeCell Path;
		public bool Seen;
		public GodotRideVM Script = null!;
		public int Speed;
	}

	private readonly Dictionary<ulong, Attraction> _attractions = [];
	private readonly List<NativeRide> _rides = [];
	private int _nextRide = 1;

	public IReadOnlyList<NativeRide> Rides => _rides;

	/// <summary>The attraction of a placed object, or null while no visitor can head for it.</summary>
	internal NativeRide? RideAt( Node3D root )
		=> _attractions.GetValueOrDefault( root.GetInstanceId() )?.Ride;

	/// <summary>The speed a ride wears at, or null before any queue reaches it.</summary>
	internal int? SpeedOf( Node3D root ) => _attractions.GetValueOrDefault( root.GetInstanceId() )?.Speed;

	internal void SetSpeed( Node3D root, int speed )
	{
		if ( _attractions.GetValueOrDefault( root.GetInstanceId() ) is { } attraction )
			attraction.Speed = speed;
	}

	// The script answers VAR_BREAKSTAT with VAR_BROKEN; 005e5960 then shuts the ride for good.
	private void AgeRides( uint turn )
	{
		foreach ( var attraction in _attractions.Values )
		{
			var ride = attraction.Ride;
			ride.Age( turn, attraction.Speed );
			if ( ride.Script.Get( "VAR_BROKEN" ) != 0 &&
				 _level.GetRideStatus( attraction.Root ) is RideStatus.Open or RideStatus.Closed )
				_level.SetRideStatus( attraction.Root,
					(byte)ride.Life == 0 ? RideStatus.Condemned : RideStatus.BrokenDown );
		}
	}

	private static NativeCell Native( Vector2I coord ) => new( (byte)coord.Y, (byte)(coord.X - ColumnShift) );

	private void SyncRides()
	{
		foreach ( var attraction in _attractions.Values )
			attraction.Seen = false;

		foreach ( var (root, info, cells, entrance, path, exit) in _level.QueueLayouts() )
		{
			if ( !info.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase ) ||
				 root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( vm => vm.TakesPassengers ) is not { } script )
				continue;

			var tiles = cells.Select( Native ).ToArray();
			if ( !_attractions.TryGetValue( root.GetInstanceId(), out var attraction ) )
			{
				// Nobody heads for a queue that has not reached a path yet.
				if ( path == null )
					continue;
				var ride = new NativeRide( _nextRide++, Settings( info ),
					new NativeRideQueue( tiles, Native( entrance ), Native( path.Value ) ), new Script( script ) );
				attraction = new Attraction( ride, root ) { Tiles = tiles, Path = ride.Queue.Path,
					Script = script, Speed = info.Upgrades.FirstOrDefault()?.InitSpeed ?? 50 };
				_map.SetQueue( tiles, attraction.Path );
				_attractions.Add( root.GetInstanceId(), attraction );
				_rides.Add( ride );
			}
			else if ( !tiles.SequenceEqual( attraction.Tiles ) || path != null && Native( path.Value ) != attraction.Path )
			{
				_map.ClearQueue( attraction.Tiles, attraction.Path );
				attraction.Tiles = tiles;
				if ( path != null )
					attraction.Path = Native( path.Value );
				_map.SetQueue( tiles, attraction.Path );
				attraction.Ride.Queue.Reshape( tiles, Native( entrance ), attraction.Path );
			}

			attraction.Seen = true;
			attraction.Ride.Open = path != null && _level.GetRideStatus( root ) == RideStatus.Open &&
				script.GetVarByName( "VAR_BROKEN" ) == 0;
			attraction.Ride.Exit = exit is { } tile ? Native( tile ) : null;
			attraction.Ride.ExitDoor = exit is { } stub ? Door( root, stub ) : null;
			attraction.Ride.AgeDays = _level.AttractionAge( root );
		}

		foreach ( var (id, attraction) in _attractions.Where( pair => !pair.Value.Seen ).ToList() )
		{
			_visitors.RemoveRide( attraction.Ride );
			_map.ClearQueue( attraction.Tiles, attraction.Path );
			_rides.Remove( attraction.Ride );
			_attractions.Remove( id );
		}
	}

	/// <summary>
	/// Draws a rider the script has on a bounce node. Other rides keep theirs out of sight.
	/// </summary>
	private void DrawRider( NativeVisitor visitor, Body body, Camera3D camera, bool firstPerson )
	{
		var attraction = _attractions.Values.FirstOrDefault( entry => entry.Ride.Id == visitor.RideId );
		if ( attraction != null && _level.TryGetArenaRider( attraction.Root, visitor.Id, out var seat ) )
		{
			body.Node.Visible = Show( visitor, body, camera, firstPerson, seat, 0, 0 );
			return;
		}

		body.Node.Visible = attraction != null && IsInstanceValid( attraction.Script ) &&
			attraction.Script.TryGetBouncer( visitor.Id, out var node, out var floor, out var milliseconds ) &&
			Show( visitor, body, camera, firstPerson,
				new Vector3( node.X, NativeBounce.Height( node.Y, floor, visitor.Id, milliseconds, attraction.Speed ), node.Z ),
				NativeBounce.Animation, NativeBounce.Frame( milliseconds ) );
	}

	private static RideSettings Settings( TpiObjectInfo info ) => new(
		System.HashCode.Combine( info.Category, info.Id ), info.Usage.ExcitementLevel,
		info.Upgrades.FirstOrDefault()?.QueueWaitTimeConstant ?? 0, info.RunsContinuously,
		info.KidScorePct, info.ParentScorePct, info.GrandparentScorePct, info.Usage.HappinessEffect,
		info.Upgrades.FirstOrDefault()?.InitDuration ?? 0, info.Upgrades.FirstOrDefault()?.InitSpeed ?? 0,
		info.Usage.EntryCellX, info.Usage.EntryCellY, info.Usage.ExitCellX, info.Usage.ExitCellY,
		info.Upgrades.FirstOrDefault() is { } level
			? new RideWear( level.WearRate, info.Usage.MaxSpeed, level.RedLineSpeed, info.Usage.MaxCapacity,
				level.RedLineCapacity, info.BreakBelow, info.IsSpecial )
			: null );

	// The footprint tile the exit path leads out of.
	private static NativeCell? Door( Node3D root, Vector2I stub )
	{
		foreach ( var cell in root.GetMeta( "footprint" ).AsGodotArray<Vector2I>() )
			if ( (cell - stub).LengthSquared() == 1 )
				return Native( cell );
		return null;
	}

	private string DescribeRides() => string.Concat( _rides.Select( ride =>
		$" | ride {ride.Id} open={ride.Open} queue {ride.Queue.People.Count}/{ride.Queue.Length} tol {ride.Tolerance} " +
		$"on {ride.Script.Get( "VAR_ONRIDE" )} off {ride.Script.Get( "VAR_LETMEOFF" )}" ) );
}
