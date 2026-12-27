using Godot;
using System;
using System.Collections.Generic;
using OpenTP.Simulation.Staff;

/// <summary>The research teams and their shared work rate.</summary>
public sealed partial class IncResearchLabDialog : Control
{
	private const int SlotCount = 2;

	private sealed record Slot( Label Title, Label Description, ProgressBar Progress, Button Edit, Button Cancel );

	private readonly Slot[] _slots = new Slot[SlotCount];
	private readonly Texture2D?[] _effortFaces = new Texture2D?[9];
	private Control _panel = null!;
	private HBoxContainer _overview = null!;
	private VSlider _workRateSlider = null!;
	private Label _workRateValue = null!;
	private TextureRect _researcherFace = null!;
	private Button _newProject = null!;
	private Label _status = null!;
	private bool _helping;
	private LevelLoader _loader = null!;
	private GameUiScale _scale;
	private Action _closeAction = null!;

	public void Init( LevelLoader loader, GameUiScale scale )
	{
		_loader = loader;
		_scale = scale;
		_closeAction = CloseDialog;

		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		Build();
	}

	public void Open()
	{
		if ( !_panel.Visible )
			UiWindowStack.Push( _closeAction );
		_panel.Visible = true;
		RefreshState();
	}

	public void CloseDialog()
	{
		CloseChooser();
		UiWindowStack.Remove( _closeAction );
		_panel.Visible = false;
		_helping = false;
	}

	public override void _Process( double delta )
	{
		if ( _panel.Visible )
			RefreshState();
	}

	private void Build()
	{
		_panel = new Control { Name = "ResearchPanel", Visible = false, ClipContents = true };
		_panel.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_panel.OffsetLeft = _scale.F( 58 );
		_panel.OffsetRight = -_panel.OffsetLeft;
		_panel.OffsetTop = _scale.F( 64 );
		_panel.OffsetBottom = -_panel.OffsetTop;
		AddChild( _panel );
		IncWindowSkin.Backdrop( _panel );

		var padding = new MarginContainer();
		padding.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		foreach ( var side in new[] { "left", "top", "right", "bottom" } )
			padding.AddThemeConstantOverride( "margin_" + side, _scale.I( 12 ) );
		_panel.AddChild( padding );
		var outer = new VBoxContainer();
		outer.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		padding.AddChild( outer );

		var header = new HBoxContainer { CustomMinimumSize = _scale.V( 0, 34 ) };
		outer.AddChild( header );
		header.AddChild( IncWindowSkin.Title( UiText.Line( UiString.ResearchLab ), _scale.Value ) );
		header.AddChild( IncWindowSkin.Help( _scale.F( 32 ), () =>
		{
			_helping = !_helping;
			if ( _chooser.Visible )
				ShowProjectDescription();
		} ) );
		header.AddChild( IncWindowSkin.Close( _scale.F( 32 ), CloseDialog ) );

		_overview = new HBoxContainer { Name = "ResearchOverview", SizeFlagsVertical = SizeFlags.ExpandFill };
		_overview.AddThemeConstantOverride( "separation", _scale.I( 14 ) );
		outer.AddChild( _overview );

		var teams = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		teams.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		_overview.AddChild( teams );
		_incSlots = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		_incSlots.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		teams.AddChild( _incSlots );
		for ( int i = 0; i < SlotCount; i++ )
			_slots[i] = BuildSlot( _incSlots, i );
		BuildWorldSlots( teams );

		var footer = new HBoxContainer();
		footer.AddThemeConstantOverride( "separation", _scale.I( 10 ) );
		teams.AddChild( footer );
		_status = Text( "", 13 );
		_status.Name = "ResearchStatus";
		_status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		footer.AddChild( _status );
		_newProject = MakeButton( "ResearchStart", UiString.ResearchStartProject, () => Choose( null ) );
		footer.AddChild( _newProject );
		var done = IncButton.Create( _loader, "okay", _scale.V( 32, 32 ), Local( "Close", "Fermer" ) );
		done.Name = "ResearchDone";
		done.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		done.Pressed += CloseDialog;
		footer.AddChild( done );

		BuildWorkRate( _overview );
		BuildChooser( outer );
	}

	private Slot BuildSlot( VBoxContainer teams, int index )
	{
		var card = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		card.AddThemeStyleboxOverride( "panel", IncWindowSkin.Rim(
			IncWindowSkin.Box( UiTheme.Color( "window/tree" ), _scale.I( 10 ), _scale.I( 10 ) ) ) );
		teams.AddChild( card );

		var section = new VBoxContainer();
		section.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		card.AddChild( section );
		var title = Text( "", 17 );
		title.Name = $"ResearchTitle{index}";
		section.AddChild( title );
		var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		section.AddChild( row );

		var screen = Screen();
		screen.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild( screen );
		var info = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		screen.AddChild( info );
		var description = Text( "", 13 );
		description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		info.AddChild( description );
		var progress = new ProgressBar { CustomMinimumSize = _scale.V( 0, 17 ) };
		info.AddChild( progress );

		var actions = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		actions.AddThemeConstantOverride( "separation", _scale.I( 6 ) );
		row.AddChild( actions );
		var edit = MakeButton( $"ResearchEdit{index}", UiString.ResearchEditProject, () => Choose( index ) );
		var cancel = MakeButton( $"ResearchCancel{index}", UiString.ResearchCancelProject, () => Lab?.Cancel( index ) );
		actions.AddChild( edit );
		actions.AddChild( cancel );
		return new Slot( title, description, progress, edit, cancel );
	}

	private void BuildWorkRate( HBoxContainer body )
	{
		var sidebar = Screen();
		sidebar.CustomMinimumSize = _scale.V( 115, 0 );
		body.AddChild( sidebar );
		var column = new VBoxContainer();
		column.AddThemeConstantOverride( "separation", _scale.I( 8 ) );
		sidebar.AddChild( column );
		var caption = Text( UiText.Line( UiString.ResearchWorkRate ), 13 );
		caption.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild( caption );

		var textures = _loader.GetUiWadTextures();
		for ( int i = 0; i < _effortFaces.Length; i++ )
			_effortFaces[i] = textures.GetValueOrDefault( $"effort{i + 1}" );

		var gauge = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
			CustomMinimumSize = _scale.V( 44, 105 ), MouseFilter = MouseFilterEnum.Ignore };
		column.AddChild( gauge );
		var empty = new StyleBoxEmpty();
		if ( textures.TryGetValue( "effortslid", out var rail ) )
		{
			// The rail occupies only the left strip of its WAD texture.
			var track = new NinePatchRect { Texture = rail, RegionRect = rail.GetImage().GetUsedRect(),
				PatchMarginTop = 28, PatchMarginBottom = 22, MouseFilter = MouseFilterEnum.Ignore };
			track.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
			gauge.AddChild( track );
		}
		_workRateSlider = new VSlider { Name = "ResearchWorkRate", MinValue = 0, MaxValue = 100, Step = 1 };
		_workRateSlider.SetAnchorsAndOffsetsPreset( LayoutPreset.FullRect );
		_workRateSlider.OffsetTop = _scale.F( 19 );
		_workRateSlider.OffsetBottom = -_scale.F( 19 );
		if ( rail != null )
		{
			foreach ( var style in new[] { "slider", "grabber_area", "grabber_area_highlight" } )
				_workRateSlider.AddThemeStyleboxOverride( style, empty );
		}
		if ( textures.TryGetValue( "b_vscroller", out var grip ) )
		{
			foreach ( var state in new[] { "grabber", "grabber_highlight", "grabber_disabled" } )
				_workRateSlider.AddThemeIconOverride( state, grip );
		}
		_workRateSlider.ValueChanged += rate =>
		{
			if ( Lab is { } lab )
				lab.WorkRate = (int)rate;
			ShowWorkRate( (int)rate );
		};
		gauge.AddChild( _workRateSlider );

		_researcherFace = new TextureRect { Name = "ResearcherEffort", CustomMinimumSize = _scale.V( 64, 64 ),
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore };
		column.AddChild( _researcherFace );
		_workRateValue = Text( "", 15 );
		_workRateValue.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild( _workRateValue );
	}

	private void ShowWorkRate( int rate )
	{
		// ResearchScreen's slider event maps 0–100 to the nine effort frames.
		var face = _effortFaces[Math.Clamp( rate, 0, 100 ) * 8 / 100];
		_researcherFace.Texture = face;
		_researcherFace.Visible = face != null;
		_workRateValue.Text = $"{rate}%";
	}

	private void RefreshState()
	{
		if ( _chooser.Visible && _choosingFor != Lab )
			CloseChooser();

		var world = Lab?.World;
		_incSlots.Visible = _newProject.Visible = world == null;
		_worldSlots.Visible = world != null;
		if ( world != null ) RefreshWorldSlots( world );
		for ( int i = 0; world == null && i < SlotCount; i++ )
		{
			var slot = _slots[i];
			var project = Lab?.Project( i );
			slot.Title.Text = project == null ? UiText.Line( UiString.ResearchNoProject ) : ProjectTitle( project.ObjectId, project.Level );
			slot.Description.Text = project == null ? UiText.Line( UiString.ResearchClickNew )
				: Scientists == 0 ? UiText.Line( UiString.ResearchSuspendNoSci ) : UiText.Line( UiString.ResearchProgress ).Replace( "{4}", project.Percent.ToString() );
			slot.Progress.Visible = project != null;
			slot.Progress.Value = project?.Percent ?? 0;
			slot.Edit.Disabled = slot.Cancel.Disabled = project == null || _chooser.Visible;
		}

		_newProject.Disabled = Lab == null || (Lab.Project( 0 ) != null && Lab.Project( 1 ) != null);
		_workRateSlider.Editable = Lab != null;
		_workRateSlider.SetValueNoSignal( Lab?.WorkRate ?? 0 );
		ShowWorkRate( Lab?.WorkRate ?? 0 );

		int hired = _loader.Staff?.HiredCount( SimulationStaffRole.Researcher ) ?? 0;
		_status.Text = _helping && world != null
			? Local( "Choose a project in each category and distribute the researchers’ effort with the sliders.",
				"Choisissez un projet par catégorie et répartissez le travail des chercheurs avec les curseurs." )
			: _helping ? Local( "Scientists develop new attractions and research park expansions.", "Les chercheurs développent de nouvelles attractions et étudient les agrandissements du parc." )
			: !_loader.IsWorldPark && !_loader.HasResearchRoom() ? UiText.Line( 104 )
			: hired == 0 ? UiText.Line( 105 )
			: Local( $"{Scientists} of {hired} scientists at work", $"{Scientists} chercheurs au travail sur {hired}" );
	}

	private Label Text( string text, int size )
	{
		var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
		label.AddThemeFontSizeOverride( "font_size", _scale.I( size ) );
		label.AddThemeColorOverride( "font_color", Colors.White );
		return label;
	}

	private Button MakeButton( string name, int caption, Action pressed )
	{
		var button = new Button { Name = name, Text = UiText.Line( caption ), CustomMinimumSize = _scale.V( 108, 30 ) };
		button.AddThemeFontSizeOverride( "font_size", _scale.I( 14 ) );
		button.Pressed += pressed;
		return button;
	}

	private PanelContainer Screen()
	{
		var screen = new PanelContainer();
		screen.AddThemeStyleboxOverride( "panel", IncWindowSkin.Screen( _scale.Value ) );
		return screen;
	}

	private static string Local( string english, string french )
		=> GameOptions.Language == GameLanguage.French ? french : english;
}
