namespace OpenTP.Simulation.Research;

public sealed partial class ResearchLab
{
	public WorldResearchBoard? World { get; private set; }

	public void ConfigureWorld( WorldResearchSettings settings, IEnumerable<WorldResearchBoard.Definition> definitions,
		Func<int, bool> revealed )
	{
		WorkRate = settings.StartingWorkLoad;
		World = new WorldResearchBoard( this, settings, definitions, revealed );
	}

	internal void CompleteWorld( ResearchProject project )
	{
		if ( project.Level == 0 ) _done.Add( project.ObjectId );
		else _upgrades[project.ObjectId] = project.Level;
	}
}

/// <summary>World's five independent project selectors, sharing one workforce.</summary>
public sealed class WorldResearchBoard
{
	public const int Categories = 5;
	private const int Upgrades = 4;
	public sealed record Definition( int Id, int Category, int Group, int BaseCost,
		int FirstCost = 0, int SecondCost = 0, int ParentId = 0 );
	public sealed record Snapshot( int[] Effort, int[] Selected, ResearchLab.ProjectState[] Pending );

	private sealed record Entry( Definition Info, ResearchProject Project )
	{
		public int Category => Project.Level > 0 ? Upgrades : Info.Category;
		public int Group => Project.Level > 0 ? 0 : Info.Group;
	}

	private readonly ResearchLab _lab;
	private readonly WorldResearchSettings _settings;
	private readonly Func<int, bool> _revealed;
	private readonly Dictionary<int, Definition> _definitions;
	private readonly List<Entry> _pending = [];
	private readonly Entry?[] _current = new Entry?[Categories];
	private readonly int[] _effort = new int[Categories];
	private readonly int[] _group = new int[Categories];

	internal WorldResearchBoard( ResearchLab lab, WorldResearchSettings settings, IEnumerable<Definition> definitions,
		Func<int, bool> revealed )
	{
		_lab = lab;
		_settings = settings;
		_revealed = revealed;
		_definitions = definitions.DistinctBy( d => d.Id ).ToDictionary( d => d.Id );
		Reset();
	}

	// 00503b30 with category 5 counts every unfinished entry, including
	// unselected projects and upgrades that still require their parent.
	public int PendingCount => _pending.Count;

	// F1 only. Include the attachments that are never independent shop entries.
	internal IEnumerable<ResearchLab.UpgradePath> DebugCatalogue()
		=> _definitions.Values.Select( d => new ResearchLab.UpgradePath( d.Id, d.BaseCost,
			d.Category == Upgrades ? null : d.FirstCost, d.Category == Upgrades ? null : d.SecondCost ) );

	public ResearchProject? Current( int category ) => _current[category]?.Project;
	public int Effort( int category ) => _effort[category];
	public void SetEffort( int category, int value ) => _effort[category] = Math.Clamp( value, 0, 100 );

	// 005031a0, 00503330. Keep a reproducible definition order across file systems.
	private void Reset()
	{
		_pending.Clear();
		Array.Clear( _current );
		foreach ( var info in _definitions.Values.OrderBy( d => d.Id ) )
			if ( info.BaseCost > 0 && !_lab.IsDone( info.Id ) )
				_pending.Add( new Entry( info, new ResearchProject( info.Id, info.BaseCost ) ) );
			else QueueUpgrade( info );

		for ( int i = 0; i < Categories; i++ )
		{
			SetEffort( i, _settings.Effort[i] );
			_group[i] = 1;
			Move( i, 1 );
			UpdateGroup( i );
		}
	}

	// 00504580 adds only the next positive tier. A track add-on is itself a
	// category-four base project, never a new tier of the parent attraction.
	private void QueueUpgrade( Definition info )
	{
		if ( info.Category == Upgrades ) return;
		var path = new ResearchLab.UpgradePath( info.Id, info.BaseCost, info.FirstCost, info.SecondCost );
		if ( _lab.NextUpgrade( path ) is { } project ) _pending.Add( new Entry( info, project ) );
	}

	private void UpdateGroup( int category )
	{
		if ( category == Upgrades ) return; // All supplied upgrades belong to group zero.
		_group[category] = _settings.AvailableGroup( _definitions.Values
			.Where( d => d.Category == category && d.BaseCost > 0 )
			.Select( d => (d.Group, _lab.IsDone( d.Id )) ) );
	}

	// 0050357d..005035e6 checks both the parent's base and the mystery ticket.
	private bool Eligible( Entry entry, int category )
	{
		if ( entry.Category != category || entry.Group > _group[category] ||
			entry.Project.Progress >= entry.Project.Goal ) return false;
		if ( category != Upgrades ) return true;
		int id = entry.Info.ParentId != 0 ? entry.Info.ParentId : entry.Info.Id;
		return _definitions.TryGetValue( id, out var parent ) &&
			(parent.BaseCost <= 0 || _lab.IsDone( id )) && _revealed( id );
	}

	// 005034f0 / 005036a0. Changing the selection never resets work.
	public bool Move( int category, int direction )
	{
		var old = _current[category];
		int index = old == null ? (direction < 0 ? 0 : -1) : _pending.IndexOf( old );
		for ( int i = 0; i < _pending.Count; ++i )
		{
			index = (index + (direction < 0 ? -1 : 1) + _pending.Count) % _pending.Count;
			var next = _pending[index];
			if ( !Eligible( next, category ) ) continue;
			_current[category] = next;
			return next != old;
		}
		_current[category] = null;
		return false;
	}

	// 00503430 totals only unfinished, active projects, once per researcher.
	public void Tick( uint turn, int grade )
	{
		if ( turn % 20 != 0 || (uint)grade >= _settings.Abilities.Length || _lab.WorkRate <= 0 ) return;
		int total = 0;
		for ( int c = 0; c < Categories; c++ )
		{
			if ( _current[c] == null ) Move( c, 1 );
			if ( _current[c] != null ) total += _effort[c];
		}
		if ( total == 0 ) return;
		for ( int c = 0; c < Categories; c++ )
		{
			if ( _effort[c] == 0 || _current[c] is not { } entry ) continue;
			var project = entry.Project;
			project.Progress += WorldResearchSettings.Gain( _effort[c], total, _lab.WorkRate, _settings.Abilities[grade] );
			if ( project.Progress < project.Goal ) continue;
			_lab.CompleteWorld( project );
			UpdateGroup( c );
			QueueUpgrade( entry.Info );
			// Advance from the old index, with the completed entry excluded.
			Move( c, 1 );
			_pending.Remove( entry );
		}
	}

	// Persist order as well as parked work. Finishing a base project appends
	// a tier at the tail, so sorting again on every load would change "next".
	internal Snapshot Capture() => new( [.. _effort],
		Array.ConvertAll( _current, e => e == null ? -1 : _pending.IndexOf( e ) ),
		_pending.Select( e => new ResearchLab.ProjectState( e.Info.Id, (int)e.Project.Goal,
			e.Project.Progress, e.Project.Level ) ).ToArray() );

	internal static void Validate( Snapshot s )
	{
		if ( s.Effort?.Length != Categories || s.Effort.Any( n => n is < 0 or > 100 ) ||
			s.Selected?.Length != Categories || s.Pending == null ||
			s.Selected.Any( i => i < -1 || i >= s.Pending.Length ) ||
			s.Selected.Where( i => i >= 0 ).GroupBy( i => i ).Any( g => g.Count() > 1 ) )
			throw new InvalidDataException( "Invalid World research selectors." );
		var used = new HashSet<int>();
		foreach ( var p in s.Pending )
			if ( p == null || !used.Add( p.ObjectId ) || p.Level is < 0 or > 2 || p.Goal <= 0 ||
				!float.IsFinite( p.Progress ) || p.Progress < 0 || p.Progress >= p.Goal )
				throw new InvalidDataException( "Invalid pending World research." );
	}

	internal void Restore( ResearchLab.Snapshot state )
	{
		Reset();
		var byId = _pending.ToDictionary( e => e.Info.Id );
		Entry Recover( ResearchLab.ProjectState p )
		{
			if ( !byId.Remove( p.ObjectId, out var entry ) || entry.Project.Level != p.Level || entry.Project.Goal != p.Goal )
				throw new InvalidDataException( "Research project does not match the World catalogue." );
			entry.Project.Progress = p.Progress;
			return entry;
		}
		if ( state.World is not { } s )
		{
			// Old World saves used two Inc slots, independent of category.
			foreach ( var p in state.Teams.OfType<ResearchLab.ProjectState>() )
			{
				var entry = Recover( p );
				_current[entry.Category] = entry;
			}
			return;
		}
		_pending.Clear();
		foreach ( var p in s.Pending ) _pending.Add( Recover( p ) );
		_pending.AddRange( byId.Values ); // New definitions in an updated catalogue.
		for ( int c = 0; c < Categories; ++c )
		{
			_effort[c] = s.Effort[c];
			var next = s.Selected[c] < 0 ? null : _pending[s.Selected[c]];
			if ( next != null && !Eligible( next, c ) )
				throw new InvalidDataException( "Invalid active World research project." );
			_current[c] = next;
		}
	}
}
