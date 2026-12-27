using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;

// The attractions as the visitors see them: queue tiles on the native map, and the variables
// of each script. Only rides whose passengers the script machine handles are offered.
public sealed partial class ParkVisitors
{
	private sealed class Script( GodotRideVM vm, TpiObjectInfo info ) : INativeRideScript
	{
		public int WhichTrackType { get; } = info.Bumper?.WhichTrackType ?? 0;

		public int Get( string name ) => vm.GetVarByName( name );

		public void Set( string name, int value ) => vm.SetVar( name, value );
	}

	// A shop whose script hands out nothing: it serves one person at a time, out of sight.
	private sealed class Counter : INativeRideScript
	{
		private const int ServingTurns = 12;
		private readonly Dictionary<string, int> _variables = new() { ["VAR_CAPACITY"] = 1 };
		private int _left;

		public sealed record State( Dictionary<string, int> Variables, int Left );
		public State Capture() => new( new( _variables ), _left );
		public void Restore( State s )
		{
			_left = s.Left;
			_variables.Clear();
			foreach ( var pair in s.Variables ) _variables.Add( pair.Key, pair.Value );
		}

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

	private sealed class Attraction( NativeRide ride, Node3D root, int typeId )
	{
		public readonly NativeRide Ride = ride;
		public readonly int TypeId = typeId;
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
		{
			attraction.Speed = speed;
			if ( _level.KartTrackOf( root ) != null )
			{
				attraction.Ride.KartSpeed = speed;
				_level.SetCircuitSpeed( root, speed );
			}
			if ( _parkName == "water" && attraction.TypeId == 2103 ) attraction.Script?.SetRideSpeed( speed );
		}
	}

	public void Boarded( NativeRide ride, bool photo )
	{
		if ( _attractions.Values.FirstOrDefault( a => a.Ride == ride ) is { } entry )
			_level.NotifyBoarding( entry.TypeId, photo );
	}

	// The script answers VAR_BREAKSTAT with VAR_BROKEN; 005e5960 then shuts the ride for good.
	private void AgeRides( uint turn )
	{
		foreach ( var attraction in _attractions.Values )
		{
			var ride = attraction.Ride;
			ride.Age( turn, attraction.Speed, out bool imminent );
			if ( imminent ) _level.WarnOfWear( ride.Id, attraction.TypeId );
			if ( ride.Script.Get( "VAR_BROKEN" ) != 0 &&
				 _level.GetRideStatus( attraction.Root ) is RideStatus.Open or RideStatus.Closed )
			{
				bool condemned = (byte)ride.Life == 0;
				_level.SetRideStatus( attraction.Root, condemned ? RideStatus.Condemned : RideStatus.BrokenDown );
				// 005e59db -> 005e549d: message 7 on the transition, not every
				// turn with VAR_BREAKSTAT set. A condemned ride sends 8 instead.
				if ( !condemned ) _level.ReportBreakdown( ride.Id, attraction.TypeId, Employees );
			}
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
			if ( info.Id == 1170 && path != null && _level.IsWorldPark )
				_level.BindWorldTour( root, info, _nextRide );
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
				var settings = CircuitSettings( root, info );
				if ( info.Id == 1180 && _level.CurrentLevel == "science" )
				{
					if ( train == null ) continue;
					settings = settings with { Excitement = train.GetMeta( "track_excitement", 0 ).AsInt32(), InitDuration = 0 };
				}
				var ride = new NativeRide( _nextRide++, settings,
					new NativeRideQueue( tiles, Native( entrance ), Native( path.Value ) ),
					coaster != null ? coaster : new Script( script!, info ) )
				{
					UpgradeTiers = Tiers( info ), UpgradeLimits = Limits( info ),
				};
				attraction = new Attraction( ride, root, info.Id ) { Tiles = tiles, Path = ride.Queue.Path,
					Script = script, Coaster = coaster, Queued = true, Speed = info.Upgrades.FirstOrDefault()?.InitSpeed ?? 50 };
				if ( _level.KartTrackOf( root ) != null ) ride.KartSpeed = attraction.Speed;
				if ( _parkName == "water" && info.Id == 2103 ) script?.SetRideSpeed( attraction.Speed );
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
			if ( attraction.TypeId == 1170 && _level.IsWorldPark ) _level.EndWorldTour( attraction.Root );
			if ( attraction.Queued )
				_map.ClearQueue( attraction.Tiles, attraction.Path );
			_rides.Remove( attraction.Ride );
			_attractions.Remove( id );
		}

		// 00669cc2..00669cff. Resolve both runtime IDs after registering
		// the queues and stalls, including a booth that just gained access.
		foreach ( var a in _attractions.Values )
			a.Ride.PhotoParentId = a.Ride.PhotoBoothId = 0;
		foreach ( var a in _attractions.Values )
		{
			if ( !a.Ride.Settings.IsPhotoBooth || _level.PhotoParentOf( a.Root ) is not {} parent ||
				RideAt( parent ) is not {} ride ) continue;
			a.Ride.PhotoParentId = ride.Id;
			ride.PhotoBoothId = a.Ride.Id;
		}
	}

	private static bool IsRide( TpiObjectInfo info )
		=> info.Category.Equals( "rides", System.StringComparison.OrdinalIgnoreCase );

	private static bool IsSideshow( TpiObjectInfo info )
		=> info.Category.Equals( "sideshow", System.StringComparison.OrdinalIgnoreCase );

	private static bool IsShop( TpiObjectInfo info )
		=> info.IsPhotoBooth || info.Category.Equals( "shops", System.StringComparison.OrdinalIgnoreCase );

	// Shops, side shows and toilets without a queue of their own: 005e03c0 makes the tile in
	// front of the entrance the whole queue.
	private void SyncStalls()
	{
		_bins.Clear();
		_schools.Clear();
		_labs.Clear();
		_restRooms.Clear();
		foreach ( var (root, info, anchor, _) in _level.Placed() )
		{
			// Inc 005db6e2 sets +42 bit 1. 005db505 sets +46 from the rotated entry.
			if ( !_level.IsWorldPark && info.Usage.ChillsYouOut )
			{
				foreach ( var cell in PlacementValidator.GetPlacedShapeCells( info, anchor.X, anchor.Y ) )
				{
					if ( !cell.IsEntrance ) continue;
					var (dx, dy) = cell.DoorStep( info.PlacementTurns );
					var roomDoor = new Vector2I( cell.TileX, cell.TileY );
					_restRooms.Add( new( Native( anchor ), Native( roomDoor ), Native( roomDoor + new Vector2I( dx, dy ) ) ) );
					break;
				}
			}
			// Any path against the building will do; the walk takes the first it can reach.
			if ( info.Usage.ThinkingSpace )
				_labs.AddRange( PathsAround( root ).Select( tile => Native( tile.Path ) ) );
			if ( LevelLoader.IsTrainingRoom( _level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.WadName ) )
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
				if ( info.IsPhotoBooth && vm == null ) continue;
				var counter = vm == null ? new Counter() : null;
				if ( vm != null && vm.GetVarByName( "VAR_CAPACITY" ) == 0 )
					vm.SetVar( "VAR_CAPACITY", System.Math.Max( 1, info.Upgrades.FirstOrDefault()?.InitCapacity ?? 1 ) );
				var ride = new NativeRide( _nextRide++, Settings( info ),
					new NativeRideQueue( [path], Native( door.Entrance ), path ),
					counter != null ? counter : new Script( vm!, info ) );
				attraction = new Attraction( ride, root, info.Id ) { Tiles = [path], Path = path, Script = vm, Counter = counter };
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
	/// RSE bounce nodes use bodies. Vehicle markers use the separate Inc head sheets.
	/// </summary>
	private void DrawRider( NativeVisitor visitor, Body body, Camera3D camera, bool firstPerson )
	{
		var attraction = _attractions.Values.FirstOrDefault( entry => entry.Ride.Id == visitor.RideId );
		if ( attraction != null && _level.TryGetArenaRider( attraction.Root, visitor.Id, out var seat, out var frame ) )
		{
			var heads = _heads[visitor.Generation];
			// 0060ffcf returns the high-bit selector for group 7 at 0049a765.
			var selected = visitor.WearingCostume ? _costumeHead : heads[visitor.SpriteVariant % heads.Length];
			if ( frame is { } mounted && selected is { } sheet )
			{
				// 0069a250 attaches 0049a700's head to marker 0x80, number seat + 1.
				// This is an absolute .TPC view with its own pivot, never a mirrored walker.
				var localEye = mounted.Axes.Transposed() * (camera.GlobalPosition - seat);
				int index = RiderView.Frame( localEye, mounted.Flags );
				body.Node.Visible = index >= 0;
				if ( index < 0 ) return;
				var image = sheet.Frame( false, sheet.Animation( 0 ).FirstFrame + index );
				// 0049b673 sets scale 0.685. 00690620 disables pedestrian mirroring
				// and 006fbb38 consumes sprite roll relative to the camera.
				var roll = RiderView.Roll( index, mounted.Axes.Transposed() * camera.GlobalBasis.Y );
				body.Node.Billboard = BaseMaterial3D.BillboardModeEnum.Disabled;
				body.Node.PixelSize = PixelSize * .685f;
				body.Node.GlobalTransform = new Transform3D( camera.GlobalBasis * new Basis( Vector3.Back, roll ), seat );
				body.Node.Texture = image.Texture;
				body.Node.FlipH = false;
				body.Node.Offset = RiderView.Offset( image.X, image.Y, image.Width, image.Height, roll );
#if DEBUG
				body.Node.SetMeta( "dbg_head_frame", index );
#endif
				return;
			}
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

	private RideSettings CircuitSettings( Node3D root, TpiObjectInfo info, int tier = 0 )
	{
		var settings = Settings( info, tier );
		if ( _level.KartTrackOf( root ) is not { } track ||
			info.Bumper == null || _level.BumperController( info ) != track.Type ) return settings;
		// World 00545310 and 004e06f9..004e0756 use the same bend, straight
		// and crossing counts and 60% base as Inc.
		var stats = OpenTP.Simulation.Rides.KartTrackStats.Measure( track.Sections.Select( s => s.Type ).ToArray() );
		return settings with { Excitement = stats.BaseExcitement( settings.Excitement ) };
	}

	private RideSettings Settings( TpiObjectInfo info, int tier = 0 ) => new(
		System.HashCode.Combine( info.Category, info.Id ), info.Usage.ExcitementLevel,
		info.Upgrades.ElementAtOrDefault( tier )?.QueueWaitTimeConstant ?? 0, info.RunsContinuously,
		info.KidScorePct, info.ParentScorePct, info.GrandparentScorePct, info.Usage.HappinessEffect,
		info.Upgrades.ElementAtOrDefault( tier )?.InitDuration ?? 0, info.Upgrades.ElementAtOrDefault( tier )?.InitSpeed ?? 0,
		info.Usage.EntryCellX, info.Usage.EntryCellY, info.Usage.ExitCellX, info.Usage.ExitCellY,
		info.Upgrades.ElementAtOrDefault( tier ) is { } level
			? new RideWear( level.WearRate, info.Usage.MaxSpeed, level.RedLineSpeed, info.Usage.MaxCapacity,
				level.RedLineCapacity, info.BreakBelow, info.IsSpecial ) { Imminent = info.BreakdownImminent }
			: null,
		Stall( info ), info.Usage.InitPricePerUse )
		{
			IsPhotoBooth = info.IsPhotoBooth,
			IncAppearanceEffect = _level.IsWorldPark ? 0 : info.Usage.AppearanceEffect,
		};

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
