using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Research;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;

// The employees at work, the litter they sweep and the monthly figures.
public sealed partial class ParkVisitors
{
	private readonly List<NativeCell> _bins = [];
	private readonly Dictionary<ushort, (StaffMember Member, NativeStaff Person)> _staff = [];
	private readonly Dictionary<NativeCell, MeshInstance3D> _litter = [];

	/// <summary>Takings of shops, side shows and attractions since the park was loaded.</summary>
	public int Sales { get; private set; }

	public IEnumerable<NativeCell> SecurityCameras
	{
		get
		{
			foreach ( var (_, info, anchor, _) in _level.Placed() )
				if ( info.Usage.ProvidesSecurity ) yield return Native( anchor );
		}
	}

	private readonly List<NativeFlammable> _flammables = [];
	// Origins of the plants that still smoke, against the turn on which they stop.
	private readonly Dictionary<NativeCell, uint> _smokingPlants = [];
	private uint _turn;

	/// <summary>Placed bins and plants, latest first like the entity list (0064f3e0).</summary>
	public IEnumerable<NativeFlammable> Flammables => _flammables;

	private void SyncFlammables()
	{
		_flammables.Clear();
		if ( _level.IsWorldPark ) return;
		foreach ( var (root, info, anchor, _) in _level.Placed() )
		{
			if ( !info.Usage.HoldsLitter && !info.Usage.RequiresWatering ) continue;
			var origin = Native( anchor );
			var stands = PathsAround( root ).Select( tile => Native( tile.Path ) ).Distinct().ToArray();
			if ( info.Usage.HoldsLitter )
			{
				if ( root.GetChildren().OfType<GodotRideVM>().FirstOrDefault( vm => vm.HasVar( "VAR_BOMB" ) ) is not { } script ) continue;
				_flammables.Add( new( origin, false, stands,
					() => script.GetVarByName( "VAR_PRANKED" ) == 0 && script.GetVarByName( "VAR_ONFIRE" ) == 0,
					() =>
					{
						// 005db814..005db82c gives each bin its threshold. The port does not count
						// the litter thrown in, so the contents stay below it and the bin only smokes.
						script.SetVar( "VAR_FIRERISK", _binFireRisk );
						script.SetVar( "VAR_BOMB", 1 );
					} ) );
			}
			// vegetation.RSE is not attached to plants, which never dry in the port. A fresh
			// plant (words 133..160) smokes for 500 ms and can then be tried again.
			else _flammables.Add( new( origin, true, stands,
				() => !_smokingPlants.TryGetValue( origin, out uint until ) || _turn >= until,
				() => _smokingPlants[origin] = _turn + 1 + (uint)(0.5f / TurnSeconds) ) );
		}
		_flammables.Reverse();
	}

	public IReadOnlyList<NativeStaff> Employees => _visitors.Staff;

	private readonly List<NativeCell> _schools = [], _labs = [];

	private readonly List<NativeStaffRoom> _restRooms = [];
	public StaffCandidateTuning? EmployeeTuning => _level.IsWorldPark ? null : _level.Staff?.Settings;
	public IReadOnlyList<NativeStaffRoom> RestRooms => _restRooms;

	public IReadOnlyList<NativeCell> TrainingRooms => _schools;

	public IReadOnlyList<NativeCell> ResearchRooms => _labs;

	/// <summary>The park's research lab.</summary>
	internal ResearchLab Research { get; } = new();

	/// <summary>Whether the park may build this: nothing to research, or researched.</summary>
	internal bool IsAvailable( TpiObjectInfo info )
		=> info.Upgrades.Length == 0 || info.Upgrades[0].CostOfResearch <= 0 || Research.IsDone( info.Id );

	/// <summary>Sends an employee to the training room.</summary>
	internal bool Train( ushort entityId, int ability ) => _visitors.Train( entityId, ability );

	internal void CancelTraining( ushort entityId ) => _visitors.CancelTraining( entityId );

	internal NativeStaff? Employee( ushort entityId )
		=> _staff.TryGetValue( entityId, out var entry ) ? entry.Person : null;

	public void Trained( NativeStaff staff )
		=> _level.Staff?.Trained( (ushort)staff.Id, staff.Ability, staff.Experience );

	private void RunResearch( uint turn )
	{
		if ( _level.IsWorldPark )
		{
			if ( turn % 20 != 0 || Research.World is not { } world ) return;
			// The current World walkers expose idle and walking, both productive
			// in 00502960. Never route World scientists to an Inc lab bench.
			foreach ( var (member, person) in _staff.Values )
				if ( member.WorldGrade is { } grade && person.Job == NativeStaffJob.Researcher &&
					person.State is NativeStaffState.Idle or NativeStaffState.Walking )
					world.Tick( turn, grade );
			return;
		}
		var factor = _visitors.Staff.Where( staff => staff.Researching ).Sum( staff => staff.ResearchFactor );
		var cost = Research.Tick( turn, factor );
		if ( cost > 0 )
			_finance.Withdraw( cost );
	}

	public int LitterCount => _visitors.Litter.Count;

	/// <summary>Uses of the attractions that stand now.</summary>
	public int Customers => _rides.Sum( ride => ride.Customers );

	internal WorldAdmissionHistory WorldHistory { get; } = new();

	ushort IParkMessageReceiver.EntityId => 0xfff0;

	void IParkMessageReceiver.ReceiveParkMessage( int messageCode, GameTimeCalendarFields date )
	{
		if ( messageCode == 0x0b )
			foreach ( var ride in _rides ) ride.Ratings.CloseDay();
		if ( messageCode != 0x0c )
			return;
		if ( _level.IsWorldPark ) WorldHistory.CloseMonth( WorldAdmissions );
		foreach ( var ride in _rides )
			ride.CloseMonth();
	}

	internal void ToggleMechanic( Node3D root )
	{
		if ( RideAt( root ) is { } ride ) _visitors.ToggleMechanicRequest( ride );
	}

	public void ExitBlocked( NativeRide ride )
	{
		var attraction = _attractions.Values.FirstOrDefault( entry => entry.Ride == ride );
		if ( attraction != null && _level.GetRideStatus( attraction.Root ) == RideStatus.Open )
			_level.SetRideStatus( attraction.Root, RideStatus.Closed );
	}

	public void Repaired( NativeRide ride )
	{
		var attraction = _attractions.Values.FirstOrDefault( entry => entry.Ride == ride );
		if ( attraction != null && _level.GetRideStatus( attraction.Root ) == RideStatus.BrokenDown )
		{
			_level.SetRideStatus( attraction.Root, RideStatus.Open );
			attraction.Script?.SetVar( "VAR_BROKEN", 0 );
		}
	}

	private static NativeStaffJob Job( SimulationStaffRole role ) => role switch
	{
		SimulationStaffRole.Mechanic => NativeStaffJob.Mechanic,
		SimulationStaffRole.Entertainer => NativeStaffJob.Entertainer,
		SimulationStaffRole.Guard => NativeStaffJob.Guard,
		SimulationStaffRole.Researcher => NativeStaffJob.Researcher,
		SimulationStaffRole.Gardener => NativeStaffJob.Gardener,
		_ => NativeStaffJob.Handyman,
	};

	private void SyncStaff()
	{
		var members = _level.Staff?.Members ?? [];
		foreach ( var member in members )
		{
			if ( _staff.ContainsKey( member.EntityId ) )
				continue;
			var person = _visitors.Hire( member.EntityId, Job( member.Role ), Native( member.Tile ) );
			person.Experience = member.Experience;
			person.Wage = member.MonthlyWage;
			// Pre-grade World saves retain the existing legacy mechanic timings.
			if ( member.Role == SimulationStaffRole.Mechanic && member.WorldGrade is { } grade &&
				_level.Staff?.WorldMechanics is { } mechanics )
				person.WorldWorkDuration = mechanics.WorkDuration[grade];
			person.Morale = member.Morale;
			person.AgencyTier = member.AgencyTier;
			// Agencies give 10, 20, 30 and 50 percent more from training.
			person.TrainingBonus = member.AgencyTier switch { 0 => 10, 1 => 20, 2 => 30, _ => 50 };
			person.Ability = _level.Staff!.AbilityOf( member.EntityId );
			_staff.Add( member.EntityId, (member, person) );
		}

		foreach ( var (member, person) in _staff.Values )
			person.Zone = _level.Staff?.PatrolOf( member.EntityId ) is { } area
				? Zone( area ) : null;

		foreach ( var id in _staff.Keys.Where( id => members.All( member => member.EntityId != id ) ).ToList() )
		{
			_visitors.Fire( id );
			_staff.Remove( id );
		}
	}

	// Map tiles to native ones; the native x runs along the map's second axis.
	private static (NativeCell Min, NativeCell Max) Zone( Rect2I area )
		=> (Native( area.Position ), Native( area.End - Vector2I.One ));

	/// <summary>What an employee is doing, or null when they are not in the park yet.</summary>
	internal NativeStaffState? StateOf( ushort entityId )
		=> _staff.TryGetValue( entityId, out var entry ) ? entry.Person.State : null;

	private Vector3 Ground( NativeVector position )
	{
		var global = _level.GlobalTransform * World( position );
		if ( _level.TryGetTerrainHeightAtWorldXZ( global.X, global.Z, out var height ) )
			global.Y = height;
		return global;
	}

	private void MoveStaff( float alpha, Camera3D camera, float delta )
	{
		foreach ( var (member, person) in _staff.Values )
		{
			if ( !IsInstanceValid( member.Node ) )
				continue;
			member.Node.GlobalPosition = Ground( person.PreviousPosition )
				.Lerp( Ground( person.Walker.Position ), alpha );
			if ( member.Node is not TpiSpriteNode sprite )
				continue;

			// 00628180 → 0062852a/00628578 removes the employee sprite in
			// training, research and rest rooms (0062858a). Its shadow follows.
			sprite.Visible = person.State is not (NativeStaffState.Training or NativeStaffState.Resting) && !person.Researching;
			if ( !sprite.Visible ) continue;

			// Use the step actually taken, including the final step into a job.
			// A stationary worker keeps their heading when the camera turns.
			var moved = World( person.Walker.Position ) - World( person.PreviousPosition );
			var walking = moved.LengthSquared() > 1e-6f;
			if ( walking )
			{
				sprite.Heading = moved;
				sprite.FrameMilliseconds = NativeAnimation.FrameMilliseconds( moved.Length() / TileGrid.TileWorldSize * 65536f, false );
			}

			// 005d108a maps program 1 to ESP 1 and standing program 3 to ESP 0.
			// Cleaning (005d56a3, program 25) and repairs (005da17a, 26) both
			// use ESP 4. Cleaning holds each of the four poses twice.
			var working = person.State == NativeStaffState.Working;
			int animation = walking ? 1 : working ? 4 : 0;
			bool hold = working && person.Job is NativeStaffJob.Handyman or NativeStaffJob.Gardener;
			sprite.Animate( animation, SpriteSector( camera, sprite.Heading ), delta, hold );
		}
	}

	private void SyncLitter()
	{
		foreach ( var (cell, kind) in _visitors.Litter )
		{
			if ( _litter.ContainsKey( cell ) )
				continue;
			// A stand-in mark: the original litter scripts and their models are not ported.
			var mark = new MeshInstance3D
			{
				Name = "litter",
				Mesh = new PlaneMesh { Size = Vector2.One * TileGrid.TileWorldSize * (kind == 7 ? 0.45f : 0.25f) },
				MaterialOverride = new StandardMaterial3D
				{
					AlbedoColor = kind == 7 ? new Color( 0.45f, 0.6f, 0.15f ) : new Color( 0.55f, 0.42f, 0.25f ),
					ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				},
			};
			AddChild( mark );
			mark.GlobalPosition = Ground( NativeVector.TileCentre( cell.X, cell.Y ) ) + Vector3.Up * 0.15f;
			_litter.Add( cell, mark );
		}

		foreach ( var cell in _litter.Keys.Where( cell => !_visitors.Litter.ContainsKey( cell ) ).ToList() )
		{
			_litter[cell].QueueFree();
			_litter.Remove( cell );
		}
	}
}
