using OpenTP.Simulation.Staff;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

// OpenTP's own continuation format, not a TPWS layout. Preserve dispatcher
// state (00619ff0), including the outstanding payment and queue identity.
public sealed partial class NativeVisitors
{
	public sealed record PersonSnapshot( int Id, NativeWalker.Snapshot Walker, int ChainIndex,
		NativeVector PreviousPosition, NativeVisitorState State, int Generation, int Thought,
		bool ThoughtShown, uint ThoughtTurn, int RidesTried, int SideshowsTried,
		int PrizesWon, int Purchases, int PreferredExcitement, int Type,
		int SpriteVariant, float Happiness, float Thirst, float Hunger,
		float Toilet, float Nausea, float Litter, int Owed,
		bool Won, int Cash, int Spent, int ExitLevel,
		bool Paid, int Wait, bool Running, NativeCell Landing,
		int RideId, int QueueIndex, bool Called, int Shuffle,
		uint LastChoice, uint LastEmote, NativeVisitorState BeforeEmote, int[] Ridden, int[] Refused,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int PhotoTargetId = 0,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		NativeBalloon? Balloon = null,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		bool WearingCostume = false,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int Prank = 0 )
	{
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public bool ToiletPrank { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public int ComplaintTurns { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public bool ComplaintReported { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		public int UpsetTurns { get; init; }
		[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
		public NativeCell? FireTarget { get; init; }
	}

	public sealed record Snapshot( uint Turn, int NextId, uint Random, uint Stamp, uint[] Blocks,
		PersonSnapshot[] People, KeyValuePair<NativeCell, int>[] Litter,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int CostumesIssued = 0,
		[property: System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
		int PranksEver = 0 );

	public Snapshot Capture()
	{
		if ( _random is not ParkMapRandom random ) throw new InvalidOperationException( "Unsupported random source." );
		return new( _turn, _nextId, random.State, _map.CurrentStamp, _map.BlockStamps,
			_visitors.Select( CapturePerson ).ToArray(), [.. _litter], CostumesIssued, PranksEver );
	}

	private PersonSnapshot CapturePerson( NativeVisitor v )
	{
		var (x, y) = v.Walker.Cell;
		int index = 0;
		foreach ( var walker in _crowd.At( x, y ) )
		{
			if ( walker == v.Walker ) break;
			index++;
		}
		return new( v.Id, v.Walker.Capture(), v.State == NativeVisitorState.Riding ? -1 : index,
			v.PreviousPosition, v.State, v.Generation, v.Thought, v.ThoughtShown, v.ThoughtTurn,
			v.RidesTried, v.SideshowsTried, v.PrizesWon, v.Purchases, v.PreferredExcitement, v.Type,
			v.SpriteVariant, v.Happiness, v.Thirst, v.Hunger, v.Toilet, v.Nausea,
			v.Litter, v.Owed, v.Won, v.Cash, v.Spent, v.ExitLevel,
			v.Paid, v.Wait, v.Running, v.Landing, v.RideId, v.QueueIndex,
			v.Called, v.Shuffle, v.LastChoice, v.LastEmote, v.BeforeEmote, [.. v.Ridden], [.. v.Refused], v.PhotoTargetId, v.Balloon, v.WearingCostume, v.Prank )
		{
			ToiletPrank = v.ToiletPrank, ComplaintTurns = v.ComplaintTurns, ComplaintReported = v.ComplaintReported,
			UpsetTurns = v.UpsetTurns, FireTarget = v.FireTarget,
		};
	}

	public static void Validate( Snapshot s )
	{
		if ( s.Blocks is not { Length: 64 } || s.People == null || s.Litter == null || s.NextId <= 0 || s.CostumesIssued < 0 ||
			s.People.Any( p => p == null || p.Id <= 0 || p.Id >= s.NextId || !Enum.IsDefined( p.State ) ||
				p.Generation is < 0 or > 2 || p.Prank is < 0 or > 8 || p.SpriteVariant < 0 || (p.WearingCostume && p.SpriteVariant != 0) || p.Type is < 0 or >= 24 ||
				p.Ridden is not { Length: 4 } || p.Refused is not { Length: 4 } || p.PhotoTargetId < 0 ||
				p.ComplaintTurns < 0 || p.UpsetTurns < 0 || p.FireTarget is { X: >= 128 } or { Y: >= 128 } ||
				p.Balloon is { Colour: < 0 or > 3 } or { Life: < 1 or > 255 } ||
				p.Walker is not { Points.Length: 5, Segments.Length: 4, Index: >= 0 and < 5, WindowSize: >= 0 and <= 5 } ||
				(p.ChainIndex < 0) != (p.State == NativeVisitorState.Riding) ) ||
			s.People.Select( p => p.Id ).Distinct().Count() != s.People.Length )
			throw new InvalidDataException( "Invalid visitor checkpoint." );
	}

	public void Restore( Snapshot s )
	{
		Validate( s );
		if ( s.People.Any( p => p.Type >= _settings.Types.Count ) )
			throw new InvalidDataException( "Visitor type not present in the loaded park." );
		if ( _visitors.Count != 0 ) throw new InvalidOperationException( "Expected a new park." );
		(_turn, _nextId, CostumesIssued, PranksEver) = (s.Turn, s.NextId, s.CostumesIssued, s.PranksEver);
		if ( _random is ParkMapRandom random ) random.Cell.Seed( s.Random );
		else _random = new ParkMapRandom( s.Random );
		_map.RestoreStamps( s.Stamp, s.Blocks );
		foreach ( var pair in s.Litter ) _litter[pair.Key] = pair.Value;
		// NativeCrowd.Add inserts at the head. Preserve both the independent
		// per-tile order (0060b460) and the original dispatcher list order.
		var walkers = new Dictionary<int, NativeWalker>();
		foreach ( var p in s.People.OrderByDescending( p => p.ChainIndex ) )
		{
			var walker = new NativeWalker( _map, _crowd, p.Walker.Position, p.Walker.Mode );
			walker.Restore( p.Walker );
			if ( p.ChainIndex < 0 ) walker.Leave();
			walkers.Add( p.Id, walker );
		}
		foreach ( var p in s.People )
		{
			var person = new NativeVisitor( p.Id, walkers[p.Id] )
			{
				PreviousPosition = p.PreviousPosition, State = p.State, Generation = p.Generation,
				Thought = p.Thought, ThoughtShown = p.ThoughtShown, ThoughtTurn = p.ThoughtTurn,
				RidesTried = p.RidesTried, SideshowsTried = p.SideshowsTried, PrizesWon = p.PrizesWon,
				Purchases = p.Purchases, PreferredExcitement = p.PreferredExcitement, Type = p.Type,
				SpriteVariant = p.SpriteVariant, Happiness = p.Happiness, Thirst = p.Thirst,
				Hunger = p.Hunger, Toilet = p.Toilet, Nausea = p.Nausea,
				Litter = p.Litter, Owed = p.Owed, Won = p.Won,
				Cash = p.Cash, Spent = p.Spent, ExitLevel = p.ExitLevel,
				Paid = p.Paid, Wait = p.Wait, Running = p.Running,
				Landing = p.Landing, RideId = p.RideId, QueueIndex = p.QueueIndex,
				PhotoTargetId = p.PhotoTargetId, Balloon = p.Balloon, WearingCostume = p.WearingCostume, Prank = p.Prank,
				ToiletPrank = p.ToiletPrank, ComplaintTurns = p.ComplaintTurns, ComplaintReported = p.ComplaintReported,
				UpsetTurns = p.UpsetTurns, FireTarget = p.FireTarget,
				Called = p.Called, Shuffle = p.Shuffle, LastChoice = p.LastChoice,
				LastEmote = p.LastEmote, BeforeEmote = p.BeforeEmote,
			};
			p.Ridden.CopyTo( person.Ridden, 0 );
			p.Refused.CopyTo( person.Refused, 0 );
			_visitors.Add( person );
			_byWalker.Add( person.Walker, person );
		}
	}
}
