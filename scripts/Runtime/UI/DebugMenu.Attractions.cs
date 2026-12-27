using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class DebugMenu
{
	private ItemList _attractionList = null!;
	private readonly List<Node3D> _attractions = new();

	private void BuildAttractionsTab()
	{
		var tab = new VBoxContainer { Name = "Attractions" };
		_tabs.AddChild( tab );

		var all = new Button { Name = "DebugResearchAll", Text = "Tout rechercher dans ce parc" };
		var note = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
		void ShowResearch()
		{
			all.Disabled = _loader.Visitors == null || _loader.CurrentLevel is not
				("science" or "water" or "arabian" or "jungle" or "hallow" or "fantasy" or "space");
			note.Text = all.Disabled ? "Entre dans un parc pour effectuer les recherches." :
				"Les recherches seront sauvegardées. Les attractions mystères sont révélées pour cette session.";
		}
		all.Pressed += () =>
		{
			if ( all.Disabled || _loader.Visitors is not { } park ) return;
			var items = _loader.ObjectCatalog.GetAll().Where( item =>
				item.Metadata is { IsObstacle: false, IsSpecial: false } info &&
				(info.WhichUiType != 4 || info.IsPhotoBooth) ).ToArray();
			var result = park.Research.DebugResearchAll( items.Select( item =>
			{
				var info = item.Metadata!;
				return info.RideResearchPath() ?? new OpenTP.Simulation.Research.ResearchLab.UpgradePath(
					info.Id, info.Upgrades.FirstOrDefault()?.CostOfResearch ?? 0, null, null );
			} ) );
			foreach ( var item in items ) LobbyProgress.DebugRevealForTesting( item );
			foreach ( var dialog in GetTree().Root.FindChildren( "*", "Control", true, false ).OfType<IncAttractDialog>() )
				dialog.InvalidateDebugCatalogue();
			note.Text = $"Catalogue disponible · {result.Bases} nouveaux éléments · {result.Upgrades} améliorations";
		};
		tab.AddChild( all );
		tab.AddChild( note );
		tab.VisibilityChanged += () => { if ( tab.IsVisibleInTree() ) ShowResearch(); };
		ShowResearch();
		tab.AddChild( new Label
		{
			Text = "Status of placed attractions. Select one or more, then a status; with none selected it applies to all.",
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
		} );

		_attractionList = new ItemList
		{
			SelectMode = ItemList.SelectModeEnum.Multi,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2( 0, 160 ),
		};
		tab.AddChild( _attractionList );

		var buttons = new GridContainer { Columns = 3 };
		foreach ( var status in System.Enum.GetValues<RideStatus>() )
		{
			var value = status;
			var button = new Button { Text = status == RideStatus.BrokenDown ? "Broken (hoarding)" : status.ToString() };
			button.Pressed += () => ApplyRideStatus( value );
			buttons.AddChild( button );
		}
		tab.AddChild( buttons );

		// Golden tickets are not earned yet: the lobby's key count is set here.
		var keys = new HBoxContainer();
		keys.AddChild( new Label { Text = "Golden keys (lobby)" } );
		var count = new SpinBox { MinValue = 0, MaxValue = 10, Value = LobbyProgress.GoldenKeys };
		count.ValueChanged += value => LobbyProgress.GoldenKeys = (int)value;
		keys.AddChild( count );
		tab.AddChild( keys );

		// Coasters are not built yet: a design is only drawn, around the tile in view.
		var coaster = new Button { Text = "Preview next coaster design" };
		int design = 0;
		coaster.Pressed += () =>
		{
			var view = GetViewport().GetCamera3D();
			var middle = GetViewport().GetVisibleRect().Size / 2;
			var from = view.ProjectRayOrigin( middle );
			var along = view.ProjectRayNormal( middle );
			var ground = along.Y < -0.01f ? from - along * (from.Y / along.Y) : from;
			var name = _loader.ShowCoasterDesign( design++, _loader.MapTileAt( ground ) );
			coaster.Text = name.Length == 0 ? "No coaster design for this park" : $"Next design (showing {name})";
		};
		tab.AddChild( coaster );
		tab.VisibilityChanged += () => { if ( tab.IsVisibleInTree() ) RefreshAttractions(); };
	}

	private void RefreshAttractions()
	{
		var selected = _attractionList.GetSelectedItems().Select( i => _attractions[i] ).ToHashSet();
		_attractions.Clear();
		_attractionList.Clear();
		foreach ( var attraction in _loader.PlacedAttractions() )
		{
			_attractions.Add( attraction );
			_attractionList.AddItem( $"{attraction.Name} - {_loader.GetRideStatus( attraction )}" );
			if ( selected.Contains( attraction ) )
				_attractionList.Select( _attractions.Count - 1, single: false );
		}
	}

	private void ApplyRideStatus( RideStatus status )
	{
		var targets = _attractionList.GetSelectedItems().Select( i => _attractions[i] ).ToList();
		if ( targets.Count == 0 )
			targets = _loader.PlacedAttractions().ToList();
		foreach ( var attraction in targets.Where( GodotObject.IsInstanceValid ) )
			_loader.SetRideStatus( attraction, status );
		RefreshAttractions();
	}
}

public sealed partial class IncAttractDialog
{
	internal void InvalidateDebugCatalogue()
	{
		_catalogBuilt = false;
		RefreshOpenDialog();
	}
}
