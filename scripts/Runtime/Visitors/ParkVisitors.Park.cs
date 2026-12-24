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

	public IReadOnlyList<NativeStaff> Employees => _visitors.Staff;

	private readonly List<NativeCell> _schools = [], _labs = [];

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
		var factor = _visitors.Staff.Where( staff => staff.Researching ).Sum( staff => staff.ResearchFactor );
		var cost = Research.Tick( turn, factor );
		if ( cost > 0 )
			_finance.Withdraw( cost );
	}

	public int LitterCount => _visitors.Litter.Count;

	/// <summary>Uses of the attractions that stand now.</summary>
	public int Customers => _rides.Sum( ride => ride.Customers );

	ushort IParkMessageReceiver.EntityId => 0xfff0;

	void IParkMessageReceiver.ReceiveParkMessage( int messageCode, GameTimeCalendarFields date )
	{
		if ( messageCode != 0x0c )
			return;
		foreach ( var ride in _rides )
			ride.CloseMonth();
	}

	internal void ToggleMechanic( Node3D root )
	{
		if ( RideAt( root ) is { } ride ) _visitors.ToggleMechanicRequest( ride );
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

	private void MoveStaff( float alpha )
	{
		foreach ( var (member, person) in _staff.Values )
		{
			if ( !IsInstanceValid( member.Node ) )
				continue;
			member.Node.GlobalPosition = Ground( person.PreviousPosition )
				.Lerp( Ground( person.Walker.Position ), alpha );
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
