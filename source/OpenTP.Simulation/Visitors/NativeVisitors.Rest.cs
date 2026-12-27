using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>0062ba20 compares entity positions. 0062bccf routes to +0x46, a different tile.</summary>
public readonly record struct NativeStaffRoom( NativeCell Origin, NativeCell Entrance, NativeCell Outside );

public sealed partial class NativeVisitors
{
	// 0098e00c..30: 8/6/2/4 are type 9. Use the existing 005d7b60 check for
	// the oriented link to the path. Don't make the room a destination for guests.
	private sealed class StaffDoors( NativeParkMap ground, INativeVisitorPark park ) : INativeWalkMap
	{
		public uint GroundStamp( int x, int y ) => ground.GroundStamp( x, y );
		public uint NextStamp() => ground.NextStamp();

		public bool Closed( int x, int y, int direction, int mode )
		{
			var from = new NativeCell( (byte)x, (byte)y );
			var to = from.Step( direction );
			var rooms = park.RestRooms;
			for ( int i = 0; i < rooms.Count; i++ )
			{
				var room = rooms[i];
				if ( room.Entrance != from && room.Entrance != to ) continue;
				bool entering = room.Entrance == to;
				if ( room.Outside != (entering ? from : to) || room.Outside.X >= Size || room.Outside.Y >= Size ) return true;
				var path = ground.TileAt( room.Outside.X, room.Outside.Y );
				if ( path.Type != 1 ) return true;
				var link = (byte)(1 << (((direction + 2) & 3) * 2));
				NativeTile Tile( int tx, int ty ) => room.Entrance == new NativeCell( (byte)tx, (byte)ty )
					? new NativeTile( 9, Connections: entering ? link : (byte)0 )
					: path with { Connections = (byte)(path.Connections | link) };
				return NativeTileEdges.IsClosed( Tile, x, y, direction, mode );
			}
			return ground.Closed( x, y, direction, mode );
		}
	}

	private StaffRestTuning? RestSettings( NativeStaff staff )
		=> staff.Morale.Condition == null ? null : _park.EmployeeTuning?.Motivation?.Rest;

	// 0064f3e0 prepends each new entity. The input is placement order.
	// 0062bb02 keeps the first strictly closest entity. Neither occupancy
	// nor path accessibility participates in this selection.
	private NativeStaffRoom? NearestRoom( NativeStaff staff, uint maxSquared = uint.MaxValue )
	{
		var here = CellOf( staff.Walker );
		var rooms = _park.RestRooms;
		NativeStaffRoom? nearest = null;
		int best = int.MaxValue;
		for ( int i = rooms.Count - 1; i >= 0; i-- )
		{
			int distance = Squared( here, rooms[i].Origin );
			if ( (uint)distance > maxSquared || distance >= best ) continue;
			best = distance;
			nearest = rooms[i];
		}
		return nearest;
	}

	private static bool HeadForRest( NativeStaff staff, NativeStaffRoom room )
	{
		if ( !staff.Walker.SetDestination( Centre( room.Entrance ) ) ) return false;
		staff.RestEntrance = room.Entrance;
		staff.State = NativeStaffState.ToRest;
		return true;
	}

	// 0062bc88..0062bd69. Failure to route to the nearest room and absence
	// consume the same single ParkMap draw. Only a later walk failure is unconditional.
	private bool SeekRest( NativeStaff staff, StaffRestTuning rules )
	{
		if ( NearestRoom( staff ) is { } room && HeadForRest( staff, room ) ) return true;
		NoRestPenalty( staff, rules );
		return false;
	}

	private void NoRestPenalty( NativeStaff staff, StaffRestTuning rules )
	{
		if ( (_random.Next() & 15) == 0 )
			staff.Morale.Condition!.ChangeHappiness( -rules.NoRoom );
	}

	private void BeginPatrol( NativeStaff staff )
	{
		// 0062822d -> 0062d650. The SAM limit is compared directly to dx²+dy².
		if ( RestSettings( staff ) is { } rules && staff.Morale.Condition!.EnergyPercent < rules.SlackingEnergy &&
			NearestRoom( staff, (uint)rules.SlackingDistance ) is { } room && HeadForRest( staff, room ) )
			return;
		staff.State = NativeStaffState.Walking;
	}

	// 00629f34 checks variable 0 only on arrival. The live roster also
	// reconstructs occupancy after a cold load, dismissal or departure.
	private int Occupancy( NativeCell entrance ) => _staff.Count( member =>
		member.State == NativeStaffState.Resting && member.RestEntrance == entrance );

	private void RestTurn( NativeStaff staff )
	{
		if ( RestSettings( staff ) is not { } rules || staff.RestEntrance is not { } entrance )
		{
			Done( staff );
			return;
		}
		if ( staff.State == NativeStaffState.WaitingToRest )
		{
			WaitForRoom( staff, rules );
			return;
		}
		if ( !_park.RestRooms.Any( room => room.Entrance == entrance ) )
		{
			// 00626638..006266e0, the reserved entity was removed.
			bool inside = staff.State == NativeStaffState.Resting;
			Done( staff );
			if ( inside && NearestRoom( staff ) is { } next ) HeadForRest( staff, next );
			return;
		}
		if ( staff.State == NativeStaffState.Resting )
		{
			staff.Morale.RecoverAtRest( _park.EmployeeTuning!, staff.AgencyTier, staff.Experience );
			if ( staff.Morale.Condition!.EnergyPercent == 100 )
			{
				// 0062a33e..56 releases the room before dispatching on the same turn.
				Done( staff );
				FindWork( staff );
			}
			return;
		}

		// 00629ef0: walking to the room does not debit another patrol step.
		staff.Walker.Step();
		if ( staff.Walker.Failed )
		{
			staff.Morale.Condition!.ChangeHappiness( -rules.Inaccessible );
			Done( staff );
		}
		else if ( staff.Walker.Progress() == 0x10000 )
		{
			if ( Occupancy( entrance ) < rules.Capacity ) staff.State = NativeStaffState.Resting;
			else
			{
				staff.Walker.SetDestination( Centre( entrance ) );
				staff.State = NativeStaffState.WaitingToRest;
			}
		}
	}

	// State 35 (0062897b -> 0062ca90), including the final draw on a
	// successful retry, but no draw when the last room has disappeared.
	private void WaitForRoom( NativeStaff staff, StaffRestTuning rules )
	{
		if ( NearestRoom( staff ) is not { } room )
		{
			Done( staff );
			return;
		}
		staff.RestEntrance = room.Entrance;
		if ( Occupancy( room.Entrance ) < rules.Capacity ) HeadForRest( staff, room );
		else
		{
			staff.Walker.Step();
			if ( staff.Walker.Failed || staff.Walker.Progress() == 0x10000 )
			{
				var here = CellOf( staff.Walker );
				int x = (here.X << 16) + ((byte)_random.Next() << 8);
				int y = (here.Y << 16) + ((byte)_random.Next() << 8);
				staff.Walker.SetDestination( new NativeVector( x, y ) );
			}
		}
		NoRestPenalty( staff, rules );
	}
}
