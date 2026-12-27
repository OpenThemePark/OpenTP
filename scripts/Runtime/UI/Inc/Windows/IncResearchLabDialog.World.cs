using Godot;
using OpenTP.Simulation.Research;

public sealed partial class IncResearchLabDialog
{
	private sealed record WorldRow( Label Project, ProgressBar Progress, HSlider Effort, Label Weight );
	private readonly WorldRow[] _worldRows = new WorldRow[WorldResearchBoard.Categories];
	private VBoxContainer _incSlots = null!;
	private VBoxContainer _worldSlots = null!;

	private void BuildWorldSlots( VBoxContainer teams )
	{
		_worldSlots = new VBoxContainer { Name = "WorldResearch", Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
		teams.AddChild( _worldSlots );
		string[] categories = [ Local( "Rides", "Attractions" ), Local( "Shops", "Boutiques" ),
			Local( "Sideshows", "Stands" ), Local( "Features", "Équipements" ), Local( "Upgrades", "Améliorations" ) ];
		for ( int c = 0; c < _worldRows.Length; ++c )
		{
			int category = c;
			var card = Screen();
			card.SizeFlagsVertical = SizeFlags.ExpandFill;
			_worldSlots.AddChild( card );
			var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
			card.AddChild( column );
			var row = new HBoxContainer();
			column.AddChild( row );
			var title = Text( categories[c], 13 );
			title.CustomMinimumSize = _scale.V( 102, 0 );
			row.AddChild( title );
			Button Arrow( int direction )
			{
				var button = new Button { Name = (direction < 0 ? "WorldPrev" : "WorldNext") + category,
					Text = direction < 0 ? "‹" : "›", CustomMinimumSize = _scale.V( 30, 26 ) };
				button.AddThemeFontSizeOverride( "font_size", _scale.I( 16 ) );
				button.Pressed += () => Lab?.World?.Move( category, direction );
				return button;
			}
			row.AddChild( Arrow( -1 ) );
			var project = Text( "", 13 );
			project.Name = $"WorldProject{c}";
			project.HorizontalAlignment = HorizontalAlignment.Center;
			project.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			project.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
			row.AddChild( project );
			row.AddChild( Arrow( 1 ) );
			var effort = new HSlider { Name = $"WorldEffort{c}", MinValue = 0, MaxValue = 100, Step = 1,
				CustomMinimumSize = _scale.V( 84, 0 ) };
			effort.ValueChanged += n => Lab?.World?.SetEffort( category, (int)n );
			row.AddChild( effort );
			var weight = Text( "", 12 );
			weight.CustomMinimumSize = _scale.V( 29, 0 );
			weight.HorizontalAlignment = HorizontalAlignment.Right;
			row.AddChild( weight );
			var progress = new ProgressBar { Name = $"WorldProgress{c}", ShowPercentage = false,
				CustomMinimumSize = _scale.V( 0, 7 ) };
			column.AddChild( progress );
			_worldRows[c] = new WorldRow( project, progress, effort, weight );
		}
	}

	private void RefreshWorldSlots( WorldResearchBoard board )
	{
		for ( int c = 0; c < _worldRows.Length; ++c )
		{
			var row = _worldRows[c];
			var p = board.Current( c );
			row.Project.Text = p == null ? Local( "No project", "Aucun projet" ) :
				$"{ProjectTitle( p.ObjectId, p.Level )} · {p.Percent}%";
			row.Project.TooltipText = row.Project.Text;
			row.Progress.Value = p?.Percent ?? 0;
			row.Effort.SetValueNoSignal( board.Effort( c ) );
			row.Weight.Text = board.Effort( c ).ToString();
		}
	}
}
