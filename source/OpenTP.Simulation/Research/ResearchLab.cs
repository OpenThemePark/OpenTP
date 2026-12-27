using System;
using System.Collections.Generic;

namespace OpenTP.Simulation.Research;

/// <summary>One project of the lab: the object, the work it takes and the work done.</summary>
public sealed class ResearchProject( int objectId, int goal )
{
	public int ObjectId { get; } = objectId;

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
public sealed class ResearchLab
{
	public const int Teams = 2;
	public const float SpeedScaleDown = 0.005f;

	private readonly ResearchProject?[] _projects = new ResearchProject?[Teams];
	private readonly HashSet<int> _done = [];
	private float _owed;

	public int WorkRate { get; set; } = 85;

	public ResearchProject? Project( int team ) => _projects[team];

	public bool IsDone( int objectId ) => _done.Contains( objectId );

	/// <summary>Puts a free team on an object; false when both are busy or it is under way.</summary>
	public bool Start( int objectId, int goal )
	{
		var team = Array.IndexOf( _projects, null );
		return team >= 0 && Assign( team, objectId, goal );
	}

	/// <summary>Assigns a project to the selected team, replacing its previous project on success.</summary>
	public bool Assign( int team, int objectId, int goal )
	{
		if ( (uint)team >= Teams || _done.Contains( objectId ) || Array.Exists( _projects, p => p?.ObjectId == objectId ) )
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
				_done.Add( project.ObjectId );
				_projects[team] = null;
			}
		}

		return cost;
	}
}
