using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The two teams of the lab and the objects they can be put on.
public sealed partial class IncResearchLabDialog
{
	/// <summary>The obstacle of the current mission when it is still to be researched.</summary>
	public Func<(int Id, int Effort, string Name)?>? Obstacle;

	private PopupMenu? _choices;
	private readonly List<(int Id, int Goal)> _offered = new();

	private static readonly string[] Shelves = { "rides", "shops", "sideshow", "facilities", "features" };

	private void WireProjects()
	{
		GetProjectName = team => Lab?.Project( team ) is { } project ? NameOf( project.ObjectId ) : "";
		GetProjectProgress = team => Lab?.Project( team )?.Percent ?? 0;
		GetProjectStatus = team => Lab?.Project( team ) == null || Scientists > 0 ? "" : UiText.Line( 105 );
		GetWorkRate = () => Lab?.WorkRate ?? 0;
		OnStartNewProject = Choose;
		OnCancelProject = team => Lab?.Cancel( team );
		// Editing a project is choosing another in its place.
		OnEditProject = team =>
		{
			Lab?.Cancel( team );
			Choose();
		};
	}

	private OpenTP.Simulation.Research.ResearchLab? Lab => _loader.Visitors?.Research;

	private int Scientists => _loader.Visitors?.Employees.Count( staff => staff.Researching ) ?? 0;

	/// <summary>What is left to research: the mission obstacle, then the catalogue by cost.</summary>
	internal IEnumerable<(int Id, int Goal, string Name)> Researchable()
	{
		if ( _loader.Visitors is not { } visitors )
			yield break;
		if ( Obstacle?.Invoke() is { } obstacle && !visitors.Research.IsDone( obstacle.Id ) )
			yield return (obstacle.Id, obstacle.Effort, obstacle.Name);
		foreach ( var item in Shelves.SelectMany( shelf => _loader.ObjectCatalog.GetBySubDir( shelf ) )
					 .Where( item => item.Metadata is { } info && !visitors.IsAvailable( info ) )
					 .OrderBy( item => item.Metadata!.Upgrades[0].CostOfResearch ) )
			yield return (item.Metadata!.Id, item.Metadata.Upgrades[0].CostOfResearch, NameOf( item.Metadata.Id ));
	}

	private string NameOf( int objectId )
		=> UiText.ObjectSign( objectId )?.Replace( '\n', ' ' )
		   ?? Shelves.SelectMany( shelf => _loader.ObjectCatalog.GetBySubDir( shelf ) )
			   .FirstOrDefault( item => item.Metadata?.Id == objectId )?.Metadata?.Name
		   ?? Obstacle?.Invoke()?.Name ?? $"#{objectId}";

	private void Choose()
	{
		if ( Lab == null )
			return;
		if ( _choices == null )
		{
			_choices = new PopupMenu { Name = "ResearchChoices", MaxSize = new Vector2I( 900, 700 ) };
			_choices.AddThemeFontSizeOverride( "font_size", 24 );
			_choices.IndexPressed += index => Lab?.Start( _offered[(int)index].Id, _offered[(int)index].Goal );
			AddChild( _choices );
		}

		_choices.Clear();
		_offered.Clear();
		foreach ( var (id, goal, name) in Researchable() )
		{
			if ( Lab.Project( 0 )?.ObjectId == id || Lab.Project( 1 )?.ObjectId == id )
				continue;
			_offered.Add( (id, goal) );
			_choices.AddItem( $"{name}   $ {goal}" );
		}

		if ( _offered.Count > 0 )
			_choices.PopupCentered();
	}
}
