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

	// A shop whose script hands out nothing: it serves one person at a time, out of sight.
	private sealed class Counter : INativeRideScript
	{
		private const int ServingTurns = 12;
		private readonly Dictionary<string, int> _variables = new() { ["VAR_CAPACITY"] = 1 };
		private int _left;

		public int Get( string name ) => _variables.GetValueOrDefault( name );

		public void Set( string name, int value ) => _variables[name] = value;

		public void Tick()
		{
			if ( _left > 0 )
			{
				if ( --_left == 0 )
				{
					Set( "VAR_LETMEOFF", Get( "VAR_ONRIDE" ) );
					Set( "VAR_ONRIDE", 0 );
				}
			}
			else if ( Get( "VAR_LETMEON" ) != 0 && Get( "VAR_LETMEOFF" ) == 0 )
			{
				Set( "VAR_ONRIDE", Get( "VAR_LETMEON" ) );
				Set( "VAR_LETMEON", 0 );
				_left = ServingTurns;
			}
		}
	}

	private sealed class Attraction( NativeRide ride, Node3D root )
	{
		public readonly NativeRide Ride = ride;
		public readonly Node3D Root = root;
		public NativeCell[] Tiles = [];
		public NativeCell Path;
		public bool Seen;
		public GodotRideVM? Script;
		public Counter? Counter;
		public Coaster? Coaster;
		public bool Queued;
		public int Speed;
	}

	private readonly Dictionary<ulong, Attraction> _attractions = [];
	private readonly List<NativeRide> _rides = [];
	private int _nextRide = 1;

	public IReadOnlyList<NativeRide> Rides => _rides;

	/// <summary>The attraction of a placed object, or null while no visitor can head for it.</summary>
	internal NativeRide? RideAt( Node3D root )
		=> _attractions.GetValueOrDefault( root.GetInstanceId() )?.Ride;

	/// <summary>What the attraction of this number is called, or null.</summary>
	internal string? AttractionName( int ride )
	{
		if ( _attractions.Values.FirstOrDefault( entry => entry.Ride.Id == ride ) is not { } attraction ||
			 _level.ObjectCatalog.Get( attraction.Root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is not { } info )
			return null;
		return UiText.ObjectSign( info.Id )?.Replace( '\n', ' ' ) ?? info.Name;
	}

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
		{
			attraction.Seen = false;
			attraction.Counter?.Tick();
			attraction.Coaster?.Tick();
		}

		SyncStalls();

		foreach ( var (root, info, cells, entrance, path, exit) in _level.QueueLayouts() )
		{
			// A ride with a built track is ridden on its train, whatever its script can do.
			var train = _level.TrainOf( root );
			var script = root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( vm => vm.TakesPassengers );
			if ( !IsRide( info ) && !IsSideshow( info ) || script == null && train == null )
				continue;

			var tiles = cells.Select( Native ).ToArray();
			if ( !_attractions.TryGetValue( root.GetInstanceId(), out var attraction ) )
			{
				// Nobody heads for a queue that has not reached a path yet.
				if ( path == null )
					continue;
				var coaster = train == null ? null
					: new Coaster( train, System.Math.Max( 1, info.Upgrades.FirstOrDefault()?.InitCapacity ?? 1 ) );
				var ride = new NativeRide( _nextRide++, Settings( info ),
					new NativeRideQueue( tiles, Native( entrance ), Native( path.Value ) ),
					coaster != null ? coaster : new Script( script! ) );
				attraction = new Attraction( ride, root ) { Tiles = tiles, Path = ride.Queue.Path,
					Script = script, Coaster = coaster, Queued = true, Speed = info.Upgrades.FirstOrDefault()?.InitSpeed ?? 50 };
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
				attraction.Ride.Script.Get( "VAR_BROKEN" ) == 0;
			attraction.Ride.Exit = exit is { } tile ? Native( tile ) : null;
			attraction.Ride.ExitDoor = exit is { } stub ? Door( root, stub ) : null;
			attraction.Ride.AgeDays = _level.AttractionAge( root );
		}

		foreach ( var (id, attraction) in _attractions.Where( pair => !pair.Value.Seen ).ToList() )
		{
			_visitors.RemoveRide( attraction.Ride );
			if ( attraction.Queued )
				_map.ClearQueue( attraction.Tiles, attraction.Path );
			_rides.Remove( attraction.Ride );
			_attractions.Remove( id );
		}
	}

	private static bool IsRide( TpiObjectInfo info )
		=> info.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase );

	private static bool IsSideshow( TpiObjectInfo info )
		=> info.Category.Equals( "sideshow", System.StringComparison.OrdinalIgnoreCase );

	private static bool IsShop( TpiObjectInfo info )
		=> info.Category.Equals( "shops", System.StringComparison.OrdinalIgnoreCase );

	// Shops, side shows and toilets without a queue of their own: 005e03c0 makes the tile in
	// front of the entrance the whole queue.
	private void SyncStalls()
	{
		_bins.Clear();
		_schools.Clear();
		_labs.Clear();
		foreach ( var (root, info, anchor, _) in _level.Placed() )
		{
			// Any path against the building will do; the walk takes the first it can reach.
			if ( info.Usage.ThinkingSpace )
				_labs.AddRange( PathsAround( root ).Select( tile => Native( tile.Path ) ) );
			if ( _level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.WadName
					.StartsWith( "train_rm", System.StringComparison.OrdinalIgnoreCase ) == true )
				_schools.AddRange( PathsAround( root ).Select( tile => Native( tile.Path ) ) );
			if ( info.Usage.HoldsLitter )
				_bins.AddRange( PathsAround( root ).Select( tile => Native( tile.Path ) ) );
			if ( info.HasQueue || !IsShop( info ) && !IsSideshow( info ) && !info.Usage.ProvidesRelief )
				continue;

			if ( Front( root, info, anchor ) is not { } door )
				continue;

			var path = Native( door.Path );
			if ( !_attractions.TryGetValue( root.GetInstanceId(), out var attraction ) )
			{
				var vm = root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( child => child.TakesPassengers );
				var counter = vm == null ? new Counter() : null;
				if ( vm != null && vm.GetVarByName( "VAR_CAPACITY" ) == 0 )
					vm.SetVar( "VAR_CAPACITY", System.Math.Max( 1, info.Upgrades.FirstOrDefault()?.InitCapacity ?? 1 ) );
				var ride = new NativeRide( _nextRide++, Settings( info ),
					new NativeRideQueue( [path], Native( door.Entrance ), path ),
					counter != null ? counter : new Script( vm! ) );
				attraction = new Attraction( ride, root ) { Tiles = [path], Path = path, Script = vm, Counter = counter };
				_attractions.Add( root.GetInstanceId(), attraction );
				_rides.Add( ride );
			}
			else if ( attraction.Path != path )
			{
				attraction.Path = path;
				attraction.Tiles = [path];
				attraction.Ride.Queue.Reshape( [path], Native( door.Entrance ), path );
			}

			attraction.Seen = true;
			attraction.Ride.Open = _level.GetRideStatus( root ) == RideStatus.Open &&
				attraction.Ride.Script.Get( "VAR_BROKEN" ) == 0;
			attraction.Ride.Exit = path;
			attraction.Ride.ExitDoor = Native( door.Entrance );
			attraction.Ride.AgeDays = _level.AttractionAge( root );
		}
	}

	private IEnumerable<(Vector2I Entrance, Vector2I Path)> PathsAround( Node3D root )
	{
		var footprint = root.GetMeta( "footprint" ).AsGodotArray<Vector2I>().ToHashSet();
		foreach ( var cell in footprint )
		foreach ( var side in new[] { Vector2I.Up, Vector2I.Down, Vector2I.Left, Vector2I.Right } )
		{
			var next = cell + side;
			if ( !footprint.Contains( next ) && _level.IsVisitorPath( next.X, next.Y ) )
				yield return (cell, next);
		}
	}

	// The path in front of the entrance cell of the shape, or any path against the object.
	private (Vector2I Entrance, Vector2I Path)? Front( Node3D root, TpiObjectInfo info, Vector2I anchor )
	{
		var entrances = PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y )
			.Where( cell => cell.IsEntrance ).Select( cell => new Vector2I( cell.TileX, cell.TileY ) ).ToHashSet();
		var around = PathsAround( root ).ToList();
		var found = around.Where( pair => entrances.Contains( pair.Entrance ) ).Concat( around ).Take( 1 ).ToList();
		return found.Count == 0 ? null : found[0];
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

		body.Node.Visible = attraction?.Script != null && IsInstanceValid( attraction.Script ) &&
			attraction.Script.TryGetBouncer( visitor.Id, out var node, out var floor, out var milliseconds ) &&
			Show( visitor, body, camera, firstPerson,
				new Vector3( node.X, NativeBounce.Height( node.Y, floor, visitor.Id, milliseconds, attraction.Speed ), node.Z ),
				NativeBounce.Animation, NativeBounce.Frame( milliseconds ) );
	}

	private static StallSettings? Stall( TpiObjectInfo info )
	{
		var use = info.Usage;
		// A side show's goods are its prize, paid only to a winner.
		return IsShop( info ) ? new StallSettings( StallKind.Shop, use.InitPricePerUse, use.InitCostOfGoods,
				use.ThirstEffect, use.HungerEffect, use.VomitEffect, use.ToiletEffect, use.LitterEffect )
			: IsSideshow( info ) ? new StallSettings( StallKind.Sideshow, use.InitPricePerUse, 0, 0, 0, 0, 0, 0,
				use.InitCostOfGoods, 100 - use.InitChanceOfLosing )
			: use.ProvidesRelief ? new StallSettings( StallKind.Toilet, use.InitPricePerUse, 0, 0, 0, 0, 0, 0 )
			: null;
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
			: null,
		Stall( info ), info.Usage.InitPricePerUse );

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
		$"on {ride.Script.Get( "VAR_ONRIDE" )} off {ride.Script.Get( "VAR_LETMEOFF" )} used {ride.Customers} took {ride.Takings}" ) ) +
		$" | labs {_labs.Count} schools {_schools.Count} research {Research.Project( 0 )?.Percent ?? -1}" +
		$" | litter {LitterCount} staff {string.Join( ",", Employees.Select( staff => $"{staff.Job}:{staff.State}" ) )}";
}
