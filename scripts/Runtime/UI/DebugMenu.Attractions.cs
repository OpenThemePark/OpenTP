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
