using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace OpenTP.Simulation.Research;

/// <summary>One project of the lab: the object, the work it takes and the work done.</summary>
public sealed class ResearchProject( int objectId, int goal, int level = 0 )
{
	public int ObjectId { get; } = objectId;

	/// <summary>Project +13h. Zero is a normal project, one and two are ride upgrades.</summary>
	public int Level { get; } = level;

	public float Goal { get; } = goal;

	public float Progress { get; internal set; }

	public int Percent => Goal <= 0 ? 100 : (int)(Progress * 100 / Goal);
}

/// <summary>
/// The research lab's two teams: Research_TickActiveProjects (0061e980) and
/// Research_ApplyProgressAndUnlockProject (0061ff80). Every sixth park turn each project gains
/// the work factor of its scientists times the work rate times Research.SpeedScaleDown, and
/// that gain is paid from the account.
/// </summary>
/// <remarks>
/// OpenTPI choices: the scientists are shared evenly between the teams, and the work rate is
/// taken as +0x24ec, starting at Research.StartingWorkLoad.
/// </remarks>
public sealed partial class ResearchLab
{
	public const int Teams = 2;
	public const float SpeedScaleDown = 0.005f;

	private readonly ResearchProject?[] _projects = new ResearchProject?[Teams];
	private readonly HashSet<int> _done = [];
	private readonly Dictionary<int, int> _upgrades = [];
	private float _owed;

	// 0061e980 and 0061ff80: the unpaid fraction is shared by the teams.
	// Reassigning a project on load would both erase work and charge twice.
	public sealed record ProjectState( int ObjectId, int Goal, float Progress,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )] int Level = 0 );
	public sealed record UpgradeState( int ObjectId, int Level );
	public sealed record Snapshot( int Rate, float Owed, int[] Done, ProjectState?[] Teams, long Paid,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] UpgradeState[]? Upgrades = null,
		[property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )] WorldResearchBoard.Snapshot? World = null );

	public long Paid { get; private set; }

	public Snapshot Capture() => new( WorkRate, _owed, [.. _done],
		Array.ConvertAll( _projects, p => p == null ? null : new ProjectState( p.ObjectId, (int)p.Goal, p.Progress, p.Level ) ),
		Paid, _upgrades.Count == 0 ? null : _upgrades.Select( u => new UpgradeState( u.Key, u.Value ) ).ToArray(), World?.Capture() );

	public static void Validate( Snapshot state )
	{
		if ( state == null || state.Teams?.Length != Teams || state.Done == null || state.Rate is < 0 or > 100 ||
			state.Owed is < 0 or >= 1 || !float.IsFinite( state.Owed ) || state.Paid < 0 )
			throw new InvalidDataException( "Incomplete research checkpoint." );
		var levels = new Dictionary<int, int>();
		foreach ( var upgrade in state.Upgrades ?? [] )
			if ( upgrade == null || upgrade.Level is < 1 or > 2 || !levels.TryAdd( upgrade.ObjectId, upgrade.Level ) )
				throw new InvalidDataException( "Invalid completed ride research." );
		if ( state.World != null )
		{
			if ( state.Teams.Any( p => p != null ) )
				throw new InvalidDataException( "Simultaneous World and Inc research." );
			WorldResearchBoard.Validate( state.World );
		}
		var used = new HashSet<int>();
		foreach ( var p in state.Teams )
			if ( p != null && (!used.Add( p.ObjectId ) || p.Goal < 0 || !float.IsFinite( p.Progress ) ||
				p.Progress < 0 || p.Progress > p.Goal || p.Level is < 0 or > 2 ||
				(p.Level == 0 ? state.Done.Contains( p.ObjectId ) || levels.ContainsKey( p.ObjectId )
					: p.Goal == 0 || p.Level <= levels.GetValueOrDefault( p.ObjectId ))) )
				throw new InvalidDataException( "Invalid research project." );
	}

	public void Restore( Snapshot state )
	{
		Validate( state );
		if ( World == null && state.World != null )
			throw new InvalidDataException( "World research without a World catalogue." );
		(WorkRate, _owed, Paid) = (state.Rate, state.Owed, state.Paid);
		_done.Clear();
		_done.UnionWith( state.Done );
		_upgrades.Clear();
		foreach ( var upgrade in state.Upgrades ?? [] )
			_upgrades.Add( upgrade.ObjectId, upgrade.Level );
		if ( World != null )
		{
			World.Restore( state );
			Array.Clear( _projects );
			return;
		}
		for ( int i = 0; i < Teams; i++ )
			_projects[i] = state.Teams[i] is { } p ? new ResearchProject( p.ObjectId, p.Goal, p.Level ) { Progress = p.Progress } : null;
	}

	public int WorkRate { get; set; } = 85;

	public ResearchProject? Project( int team ) => World == null ? _projects[team] : World.Current( team );

	public bool IsDone( int objectId ) => _done.Contains( objectId );

	/// <summary>Explicit F1 cheat for the current park only. Never called by normal research.</summary>
	public (int Bases, int Upgrades) DebugResearchAll( IEnumerable<UpgradePath> catalogue )
	{
		int bases = 0, tiers = 0;
		var items = catalogue.Concat( World?.DebugCatalogue() ?? [] ).ToArray();
		var ids = items.Select( p => p.ObjectId ).ToHashSet();
		for ( int i = 0; i < _projects.Length; ++i )
			if ( _projects[i] is { } active && ids.Contains( active.ObjectId ) )
				_projects[i] = null; // Preserve unrelated work, including mission obstacles.
		foreach ( var path in items )
		{
			if ( _done.Add( path.ObjectId ) ) ++bases;
			while ( NextUpgrade( path ) is { } upgrade )
			{
				_upgrades[path.ObjectId] = upgrade.Level;
				++tiers;
			}
		}
		if ( World is { } board )
		{
			var state = Capture();
			board.Restore( state with { World = state.World! with
			{
				Selected = Enumerable.Repeat( -1, WorldResearchBoard.Categories ).ToArray(), Pending = [],
			} } );
		}
		return (bases, tiers);
	}

	/// <summary>CostOfResearch from the ride definition. Missing tiers are distinct from free tiers.</summary>
	public readonly record struct UpgradePath( int ObjectId, int BaseCost, int? FirstCost, int? SecondCost );

	// 0061fd84..0061fdb5, 0061fe70..0061ff3d. A zero-cost base is available immediately.
	// Skip non-positive costs up to the first positive one. Derive these free tiers from
	// the SAM, so viewing a menu never changes a save and old parks need no migration.
	public int AvailableLevel( int objectId, int baseCost, int? firstCost, int? secondCost )
	{
		if ( baseCost != 0 && !IsDone( objectId ) || firstCost == null ) return 0;
		int completed = _upgrades.GetValueOrDefault( objectId );
		if ( firstCost > 0 && completed < 1 ) return 0;
		return secondCost == null || secondCost > 0 && completed < 2 ? 1 : 2;
	}

	/// <summary>One category-4, group-0 project, independent of any installed ride's level.</summary>
	public ResearchProject? NextUpgrade( UpgradePath path )
	{
		var (id, baseCost, first, second) = path;
		if ( baseCost != 0 && !IsDone( id ) || Array.Exists( _projects, p => p?.ObjectId == id ) )
			return null;
		return AvailableLevel( id, baseCost, first, second ) switch
		{
			0 when first is > 0 => new ResearchProject( id, first.Value, 1 ),
			1 when second is > 0 => new ResearchProject( id, second.Value, 2 ),
			_ => null,
		};
	}

	/// <summary>Recheck the offered tier before replacing a team. Null selects the first free team.</summary>
	public bool AssignUpgrade( int? team, UpgradePath path, int level )
	{
		int slot = team ?? Array.IndexOf( _projects, null );
		if ( World != null || (uint)slot >= Teams || NextUpgrade( path ) is not { } project || project.Level != level )
			return false;
		_projects[slot] = project;
		return true;
	}

	/// <summary>Puts a free team on an object; false when both are busy or it is under way.</summary>
	public bool Start( int objectId, int goal )
	{
		var team = Array.IndexOf( _projects, null );
		return team >= 0 && Assign( team, objectId, goal );
	}

	/// <summary>Assigns a project to the selected team, replacing its previous project on success.</summary>
	public bool Assign( int team, int objectId, int goal )
	{
		if ( World != null || (uint)team >= Teams || _done.Contains( objectId ) || _upgrades.ContainsKey( objectId ) ||
			Array.Exists( _projects, p => p?.ObjectId == objectId ) )
			return false;
		_projects[team] = new ResearchProject( objectId, goal );
		return true;
	}

	public void Cancel( int team ) => _projects[team] = null;

	/// <param name="factor">The work factors of the scientists at their benches, added up.</param>
	/// <returns>What the turn's work costs.</returns>
	public int Tick( uint turn, int factor )
	{
		var busy = 0;
		foreach ( var project in _projects )
			if ( project != null )
				busy++;
		if ( turn % 6 != 0 || busy == 0 || factor <= 0 )
			return 0;

		var cost = 0;
		for ( var team = 0; team < Teams; team++ )
		{
			if ( _projects[team] is not { } project )
				continue;
			var gain = Math.Min( (float)factor / busy * WorkRate * SpeedScaleDown, project.Goal - project.Progress );
			project.Progress += gain;
			// Carried over: a single slow scientist gains less than one a turn.
			_owed += gain;
			cost += (int)_owed;
			_owed -= (int)_owed;
			if ( project.Progress >= project.Goal )
			{
				// 00620042..00620062. The catalogue ceiling is not a second base unlock.
				if ( project.Level == 0 ) _done.Add( project.ObjectId );
				else _upgrades[project.ObjectId] = project.Level;
				_projects[team] = null;
			}
		}

		Paid += cost;
		return cost;
	}
}
