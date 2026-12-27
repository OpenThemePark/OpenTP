using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTP.Simulation.Research;

public sealed partial class IncResearchLabDialog
{
	private sealed record ProjectChoice( int Id, int Cost, string Name, int Type, string Consultant, string Description,
		ResearchLab.UpgradePath? Upgrade = null, int Level = 0 );

	/// <summary>The obstacle of the current mission when it is still to be researched.</summary>
	public Func<(int Id, int Effort, string Name)?>? Obstacle;

	private static readonly string[] Shelves = { "rides", "sideshow", "shops", "facilities", "features" };
	private List<ProjectChoice> _offered = new();
	private VBoxContainer _chooser = null!;
	private readonly List<(int? Type, IncMd2Button Button)> _projectTabs = new();
	private Tree _projectList = null!;
	private Label _projectDescription = null!;
	private IncMd2Button _confirmProject = null!;
	private Action _backFromChooser = null!;
	private ResearchLab? _choosingFor;
	private int? _editSlot;
	private ResearchProject? _editingProject;
	private int _maxEffort;

	private ResearchLab? Lab => _loader.Visitors?.Research;
	private int Scientists => _loader.Visitors?.Employees.Count( staff => _loader.IsWorldPark
		? staff.Job == OpenTP.Simulation.Visitors.NativeStaffJob.Researcher &&
			staff.State is OpenTP.Simulation.Visitors.NativeStaffState.Idle or OpenTP.Simulation.Visitors.NativeStaffState.Walking
		: staff.Researching ) ?? 0;

	private IEnumerable<TpiObjectInfo> Catalogue()
		=> Shelves.SelectMany( shelf => _loader.ObjectCatalog.GetBySubDir( shelf ) )
			.Select( item => item.Metadata ).OfType<TpiObjectInfo>();

	private string ProjectName( int id )
		=> (Obstacle?.Invoke() is { } obstacle && obstacle.Id == id ? obstacle.Name : null)
			?? UiText.ObjectSign( id )?.Replace( '\n', ' ' )
			?? Catalogue().FirstOrDefault( info => info.Id == id )?.Name ?? $"#{id}";

	// The ride panel (00594f3e..00594f6c) counts the base as level 1.
	private string ProjectTitle( int id, int level )
		=> level == 0 ? ProjectName( id ) : $"{Local( "Level", "Niveau" )} {level + 1} · {ProjectName( id )}";

	private IEnumerable<ProjectChoice> Researchable()
	{
		if ( _loader.Visitors is not { } visitors )
			yield break;
		if ( Obstacle?.Invoke() is { } obstacle && !visitors.Research.IsDone( obstacle.Id ) )
			yield return new ProjectChoice( obstacle.Id, obstacle.Effort, obstacle.Name,
				UiString.ResearchTypeParkExpansion, Local( "None", "Sans" ),
				Local( "Research this operation to advance the current park expansion.",
					"Étudiez cette opération pour faire avancer l’agrandissement en cours." ) );

		foreach ( var info in Catalogue().DistinctBy( info => info.Id ).Where( info => !visitors.IsAvailable( info ) ) )
		{
			int type = info.ResearchCategory switch
			{
				0 => UiString.ResearchTypeRide, 1 => UiString.ResearchTypeShop, 2 => UiString.ResearchTypeSideshow,
				3 => UiString.ResearchTypeFeature, 4 => UiString.ResearchTypeRideUpgrade,
				5 => UiString.ResearchTypeParkExpansion, 6 => UiString.ResearchTypeFacility,
				_ => UiString.ResearchTypeSomethingElse,
			};
			var consultants = info.RequiredStaff.Select( staff => staff.StaffType switch
			{
				1 => Local( "Gardener", "Jardinier" ),
				3 => Local( "Mechanic", "Ingénieur" ),
				5 => Local( "Guard", "Gardien" ),
				_ => UiText.Line( 65 ),
			} ).Distinct();
			var description = info.RideTypeStringIndex > 0 ? UiText.Letter( "OBJECT_DESC", info.RideTypeStringIndex ) : "";
			yield return new ProjectChoice( info.Id, info.Upgrades[0].CostOfResearch,
				UiText.ObjectSign( info.Id )?.Replace( '\n', ' ' ) ?? info.Name, type,
				info.RequiredStaff.Length == 0 ? Local( "None", "Sans" ) : string.Join( ", ", consultants ), description );
		}

		if ( _loader.IsWorldPark ) yield break;
		// Keep the obstacle and ordinary projects in their existing order. Upgrade projects
		// have their own category, group zero and no consultant (0061feec..0061ff35).
		foreach ( var info in _loader.ObjectCatalog.GetBySubDir( "rides" )
			.Select( item => item.Metadata ).OfType<TpiObjectInfo>().DistinctBy( info => info.Id ) )
		{
			if ( info.RideResearchPath() is not { } path || visitors.Research.NextUpgrade( path ) is not { } upgrade )
				continue;
			string title = ProjectTitle( info.Id, upgrade.Level );
			yield return new ProjectChoice( info.Id, (int)upgrade.Goal, title, UiString.ResearchTypeRideUpgrade,
				Local( "None", "Sans" ), title + "\n" + Local(
					"Once researched, order the upgrade separately at each ride.",
					"Après la recherche, commandez l’amélioration sur chaque attraction." ), path, upgrade.Level );
		}
	}

	private void BuildChooser( VBoxContainer outer )
	{
		_backFromChooser = CloseChooser;
		_chooser = new VBoxContainer { Name = "ResearchChooser", Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
		_chooser.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		outer.AddChild( _chooser );
		BuildProjectTabs();

		_projectList = new Tree
		{
			Name = "ResearchProjects", Columns = 5, ColumnTitlesVisible = true, HideRoot = true,
			SelectMode = Tree.SelectModeEnum.Row, SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		_projectList.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen( _scale.Value ) );
		_projectList.AddThemeFontSizeOverride( "font_size", _scale.I( 14 ) );
		_projectList.AddThemeFontSizeOverride( "title_button_font_size", _scale.I( 14 ) );
		_projectList.AddThemeConstantOverride( "v_separation", _scale.I( 4 ) );
		var header = IncWindowSkin.Box( UiTheme.Color( "catalogue/column_header" ), _scale.I( 4 ), _scale.I( 4 ) );
		header.SetBorderWidthAll( _scale.I( 1 ) );
		header.BorderColor = Colors.Black;
		foreach ( var state in new[] { "title_button_normal", "title_button_hover", "title_button_pressed" } )
			_projectList.AddThemeStyleboxOverride( state, header );
		int[] captions = { UiString.ResearchColProject, UiString.ResearchColType, UiString.ResearchColConsultant,
			UiString.ResearchColEstTime, UiString.ResearchColCost };
		int[] widths = { 145, 86, 85, 100, 54 };
		for ( int i = 0; i < captions.Length; i++ )
		{
			_projectList.SetColumnTitle( i, UiText.Line( captions[i] ) );
			_projectList.SetColumnCustomMinimumWidth( i, _scale.I( widths[i] ) );
			_projectList.SetColumnClipContent( i, true );
			_projectList.SetColumnExpand( i, i != 4 );
		}
		_projectList.SetColumnExpandRatio( 0, 3 );
		_projectList.ItemSelected += ShowProjectDescription;
		_projectList.ItemActivated += ConfirmProject;
		_chooser.AddChild( _projectList );

		var footer = new HBoxContainer();
		footer.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		_chooser.AddChild( footer );
		var screen = Screen();
		screen.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		screen.CustomMinimumSize = _scale.V( 0, 66 );
		footer.AddChild( screen );
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
			VerticalScrollMode = ScrollContainer.ScrollMode.Auto };
		screen.AddChild( scroll );
		_projectDescription = Text( "", 15 );
		_projectDescription.Name = "ResearchDescription";
		_projectDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_projectDescription.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		scroll.AddChild( _projectDescription );

		_confirmProject = IncButton.Create( _loader, "okay", _scale.V( 34, 34 ), UiText.Line( UiString.ResearchStartProject ) );
		_confirmProject.Name = "ResearchConfirm";
		_confirmProject.Pressed += ConfirmProject;
		footer.AddChild( _confirmProject );
		var back = IncButton.Create( _loader, "cancel", _scale.V( 34, 34 ), Local( "Back", "Retour" ) );
		back.Name = "ResearchBack";
		back.Pressed += CloseChooser;
		footer.AddChild( back );
	}

	private void BuildProjectTabs()
	{
		var strip = new HBoxContainer { Name = "ResearchProjectTabs" };
		strip.AddThemeConstantOverride( "separation", _scale.I( 3 ) );
		_chooser.AddChild( strip );
		AddShoulder( "l1" );
		AddTab( null, "tab_text", Local( "All projects", "Tous les projets" ) );
		AddTab( UiString.ResearchTypeRide, "tab_arides" );
		AddTab( UiString.ResearchTypeSideshow, "tab_asshows" );
		AddTab( UiString.ResearchTypeShop, "tab_ashops" );
		AddTab( UiString.ResearchTypeFacility, "tab_afacility" );
		AddTab( UiString.ResearchTypeFeature, "tab_afeatures" );
		AddShoulder( "r1" );

		void AddTab( int? type, string model, string? tooltip = null )
		{
			var button = IncMd2Button.CreateFromMd2( _loader, $"{model}.MD2", _scale.V( 60, 60 ),
				tooltip ?? UiText.Line( type.GetValueOrDefault() ), sound: UiSoundPlayer.UiSound.Select );
			button.Name = model;
			button.Pressed += () => SelectProjectTab( type );
			_projectTabs.Add( (type, button) );
			strip.AddChild( IncWindowSkin.Folder( button, _scale.Value ) );
		}

		void AddShoulder( string side )
		{
			strip.AddChild( new TextureRect
			{
				Texture = GD.Load<Texture2D>( $"res://content/input/ps_{side}.png" ),
				CustomMinimumSize = _scale.V( 24, 24 ), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
			} );
		}
	}

	private void Choose( int? team )
	{
		if ( _loader.IsWorldPark || Lab is not { } lab || _chooser.Visible )
			return;
		_choosingFor = lab;
		_editSlot = team;
		_editingProject = team is { } slot ? lab.Project( slot ) : null;
		_offered = Researchable().Where( project => lab.Project( 0 )?.ObjectId != project.Id
			&& lab.Project( 1 )?.ObjectId != project.Id ).ToList();
		_maxEffort = Math.Max( 1, _offered.Select( choice => choice.Cost ).DefaultIfEmpty().Max() );

		_helping = false;
		_overview.Visible = false;
		_chooser.Visible = true;
		UiWindowStack.Push( _backFromChooser );
		SelectProjectTab( null );
		_projectList.GrabFocus();
	}

	private void SelectProjectTab( int? type )
	{
		foreach ( var (category, button) in _projectTabs )
		{
			button.SetActive( category == type );
			IncWindowSkin.Select( button, category == type, _scale.Value );
		}

		_projectList.Clear();
		var root = _projectList.CreateItem();
		for ( int i = 0; i < _offered.Count; i++ )
		{
			var choice = _offered[i];
			if ( type != null && choice.Type != type &&
				!(type == UiString.ResearchTypeRide && choice.Upgrade != null) )
				continue;
			var row = _projectList.CreateItem( root );
			row.SetMetadata( 0, i );
			row.SetMetadata( 1, choice.Id );
			row.SetMetadata( 2, choice.Level );
			row.SetText( 0, choice.Name );
			row.SetTooltipText( 0, choice.Name );
			row.SetText( 1, UiText.Line( choice.Type ) );
			row.SetText( 2, choice.Consultant );
			row.SetCellMode( 3, TreeItem.TreeCellMode.Custom );
			row.SetCustomDrawCallback( 3, Callable.From<TreeItem, Rect2>( DrawTimeEstimate ) );
			row.SetTooltipText( 3, Local( "Relative time at the same work rate", "Durée relative à cadence égale" ) );
			row.SetText( 4, OpenTP.Simulation.Finance.MoneyDisplayCore.Format( choice.Cost ) );
		}

		root.GetFirstChild()?.Select( 0 );
		ShowProjectDescription();
	}

	private void DrawTimeEstimate( TreeItem row, Rect2 cell )
	{
		int cost = _offered[row.GetMetadata( 0 ).AsInt32()].Cost;
		var margin = _scale.F( 5 );
		var height = _scale.F( 8 );
		var rail = new Rect2( cell.Position + new Vector2( margin, (cell.Size.Y - height) / 2 ),
			new Vector2( Mathf.Max( 0, cell.Size.X - 2 * margin ), height ) );
		var canvas = _projectList.GetCustomDrawingCanvasItem();
		RenderingServer.CanvasItemAddRect( canvas, rail, UiTheme.Color( "window/draw_rect" ) );
		rail.Size = new Vector2( rail.Size.X * cost / _maxEffort, height );
		RenderingServer.CanvasItemAddRect( canvas, rail, UiTheme.Color( "window/blue" ) );
	}

	private ProjectChoice? Selection
		=> _projectList.GetSelected() is { } selected ? _offered[selected.GetMetadata( 0 ).AsInt32()] : null;

	private void ShowProjectDescription()
	{
		var choice = Selection;
		_confirmProject.Disabled = choice == null;
		_projectDescription.Text = _helping
			? Local( "Select a project to read its description, then confirm to assign a team.",
				"Sélectionnez un projet pour lire sa description, puis validez pour l’attribuer à une équipe." )
			: choice?.Description ?? Local( "No projects are available.", "Aucun projet n’est disponible." );
	}

	private void ConfirmProject()
	{
		if ( !_chooser.Visible || _choosingFor is not { } lab || lab != Lab || Selection is not { } choice )
			return;
		bool applied = (_editSlot is not { } slot || lab.Project( slot ) == _editingProject) &&
			(choice.Upgrade is { } path ? lab.AssignUpgrade( _editSlot, path, choice.Level )
				: _editSlot is { } team ? lab.Assign( team, choice.Id, choice.Cost ) : lab.Start( choice.Id, choice.Cost ));
		if ( applied )
			CloseChooser();
		else
			_projectDescription.Text = Local( "The research teams have changed. Reopen the project list.",
				"Les équipes de recherche ont changé. Rouvrez la liste des projets." );
	}

	private void CloseChooser()
	{
		if ( !_chooser.Visible )
			return;
		UiWindowStack.Remove( _backFromChooser );
		_chooser.Visible = false;
		_overview.Visible = true;
		_choosingFor = null;
		_editingProject = null;
		_helping = false;
	}
}
