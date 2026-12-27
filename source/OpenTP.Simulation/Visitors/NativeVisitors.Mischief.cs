using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>A bin or a plant of an Inc park, as the two fire pranks read it.</summary>
/// <param name="Origin">The entity tile (+5, +7), from which 00618d10 and 00618ef0 measure.</param>
/// <param name="Stands">Tiles from which it can be reached.</param>
/// <param name="Prankable">Its script answers zero for VAR_PRANKED and VAR_ONFIRE.</param>
/// <param name="Ignite">Writes VAR_BOMB (bin) or VAR_SETFIRE (plant).</param>
public sealed record NativeFlammable( NativeCell Origin, bool Plant, IReadOnlyList<NativeCell> Stands,
	Func<bool> Prankable, Action Ignite );

/// <summary>The pranks that last longer than one decision: a trapped toilet, a fire, and
/// the complaints of adults to staff and to other visitors.</summary>
public sealed partial class NativeVisitors
{
	private const int Stinkbomb = 8;

	// 006150ac and 0061511d push 6. Both searches compare squared distances.
	private const int FireSight = 6;

	// 00a029xx RegionFX[5]: happiness, illness and hunger, spread over three tiles.
	private const int StinkRadius = 3, StinkHappiness = -3, StinkIllness = 3, StinkHunger = -1;

	// 005d7560: each source is truncated on its own before the sum. 00619b50 then reads the tile.
	private void SmellStinkbombs( NativeVisitor person, NativeCell cell )
	{
		int happiness = 0, illness = 0, hunger = 0;
		foreach ( var (at, kind) in _litter )
		{
			if ( kind != Stinkbomb || Distance( at, cell ) > StinkRadius ) continue;
			int share = 1 + Math.Abs( at.X - cell.X ) + Math.Abs( at.Y - cell.Y );
			happiness += StinkHappiness / share;
			illness += StinkIllness / share;
			hunger += StinkHunger / share;
		}
		if ( happiness != 0 ) Cheer( person, happiness );
		if ( illness != 0 ) person.Nausea = Bound( person.Nausea + illness );
		if ( hunger != 0 ) person.Hunger = Bound( person.Hunger + hunger );
	}

	// 00612fe1..00613250. The guard is sent after the prankster, wherever they are now.
	private void SufferToiletPrank( NativeVisitor victim, NativeRide toilet, IncPrankSettings rules )
	{
		if ( toilet.PrankedBy == 0 ) return;
		toilet.Cleanliness = Bound( toilet.Cleanliness - 2000 * 0.05f );
		if ( Person( toilet.PrankedBy ) is { } prankster ) DispatchGuard( prankster, rules );
		toilet.PrankedBy = 0;
		Cheer( victim, -_settings.BigHappinessChange );
		victim.Nausea = 95;
	}

	// 00618d10 and 00618ef0. The nearest one that can be reached, first in the list on a tie.
	private bool SeekFire( NativeVisitor visitor, NativeVisitorState state )
	{
		var here = Cell( visitor );
		int best = FireSight * FireSight;
		NativeFlammable? chosen = null;
		foreach ( var item in _park.Flammables )
		{
			if ( item.Plant != (state == NativeVisitorState.ToPlantFire) ) continue;
			int distance = Squared( here, item.Origin );
			if ( distance >= best || !item.Prankable() ) continue;
			// 005e9320 proposes a single path tile for a plant, the closest to the visitor.
			var stands = item.Stands.OrderBy( cell => Squared( here, cell ) ).Take( item.Plant ? 1 : int.MaxValue );
			if ( !stands.Any( cell => Route( visitor, cell ) ) ) continue;
			(best, chosen) = (distance, item);
		}
		if ( chosen == null ) return false;
		visitor.FireTarget = chosen.Origin;
		Enter( visitor, state );
		return true;
	}

	// 00617140 and 00617440, states 10 and 11.
	private void ToFire( NativeVisitor visitor )
	{
		int walk = Walk( visitor );
		if ( walk == 1 ) return;
		bool plant = visitor.State == NativeVisitorState.ToPlantFire;
		if ( walk == 0 && _settings.Pranks is { } rules && visitor.FireTarget is { } at &&
			_park.Flammables.FirstOrDefault( item => item.Plant == plant && item.Origin == at ) is { } target && target.Prankable() )
		{
			target.Ignite();
			Mischief( visitor, rules );
		}
		visitor.FireTarget = null;
		Enter( visitor, NativeVisitorState.Deciding );
	}

	// 0061515b and 0061519b.
	private void BeginComplaint( NativeVisitor visitor, NativeVisitorState state, IncPrankSettings rules )
	{
		visitor.ComplaintTurns = rules.WhingeDuration;
		visitor.ComplaintReported = false;
		Enter( visitor, state );
		Think( visitor, NativeThought.Complaint );
	}

	// 006161c0 and 00616100, states 24 and 25: an unmoving visitor and the block of tiles
	// that starts half an area before them. The first listener calls the guards.
	private void Complain( NativeVisitor visitor )
	{
		if ( _settings.Pranks is not { } rules || --visitor.ComplaintTurns <= 0 )
		{
			visitor.ComplaintTurns = 0;
			Enter( visitor, NativeVisitorState.Deciding );
			return;
		}
		bool rumours = visitor.State == NativeVisitorState.SpreadingRumours;
		int area = rumours ? rules.RumoursArea : rules.WhingeArea;
		var here = Cell( visitor );
		for ( int y = here.Y - area / 2, endY = y + area; y < endY; y++ )
		for ( int x = here.X - area / 2, endX = x + area; x < endX; x++ )
		{
			if ( x is < 0 or >= Size || y is < 0 or >= Size ) continue;
			foreach ( var walker in (rumours ? _crowd : _staffCrowd).At( x, y ) )
			{
				if ( rumours ? !Alarm( visitor, _byWalker[walker] ) : !HoldUp( _staff.Find( s => s.Walker == walker ) ) )
					continue;
				if ( visitor.ComplaintTurns % 30 == 0 ) Think( visitor, NativeThought.Complaint );
				if ( visitor.ComplaintReported ) continue;
				visitor.ComplaintReported = true;
				DispatchGuard( visitor, rules );
			}
		}
	}

	// 00616314..00616363. Children do not listen, nor do people in a queue, in a
	// gesture or on their way home.
	private bool Alarm( NativeVisitor teller, NativeVisitor listener )
	{
		if ( listener == teller || listener.Generation == 0 ||
			listener.State is NativeVisitorState.Emote or NativeVisitorState.Leaving or
				(>= NativeVisitorState.InQueue and <= NativeVisitorState.Admitting) ) return false;
		Enter( listener, NativeVisitorState.Upset );
		listener.BeforeEmote = NativeVisitorState.Upset;
		listener.UpsetTurns = 10;
		return true;
	}

	// 006165d5 -> 00628180(14). An employee already held up is not held up for longer,
	// yet still counts as a listener.
	private static bool HoldUp( NativeStaff? staff )
	{
		if ( staff == null ) return false;
		if ( staff.State == NativeStaffState.Upset ) return true;
		staff.BeforeUpset = staff.State;
		staff.State = NativeStaffState.Upset;
		staff.UpsetTurns = 10;
		return true;
	}
}
