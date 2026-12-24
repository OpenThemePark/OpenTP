using System.Collections.Generic;
using System.Linq;
using Godot;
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
			if ( !_staff.ContainsKey( member.EntityId ) )
				_staff.Add( member.EntityId,
					(member, _visitors.Hire( member.EntityId, Job( member.Role ), Native( member.Tile ) )) );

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
