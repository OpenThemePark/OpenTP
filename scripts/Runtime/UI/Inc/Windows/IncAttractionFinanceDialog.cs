using Godot;
using System.Linq;

/// <summary>
/// Attraction Financial Controls (UITEXT 179-189): the placed attractions with their price and
/// running cost, cumulative takings and unit cost of goods where applicable.
/// </summary>
internal sealed partial class IncAttractionFinanceDialog : IncParkWindow
{
	private Node3D? _selected;

	internal void OpenFor( Node3D root )
	{
		Open();
		_selected = root;
	}

	protected override string Caption => S( 179 );

	protected override string Explanation => T(
		"Set the price in the attraction window. Select a row to see cumulative takings.",
		"Réglez le prix dans la fenêtre de l’attraction. Sélectionnez une ligne pour voir les recettes cumulées." );

	private (Node3D Root, IGameObject Definition)[] Placed => Level.PlacedAttractions()
		.Select( root => (root, Level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )!) )
		.Where( entry => entry.Item2?.Metadata != null ).ToArray();

	protected override void Fill( VBoxContainer content )
	{
		_selected = null;
		var columns = Row( 16 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		content.AddChild( columns );

		var left = Column( 8 );
		left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		columns.AddChild( left );
		Table( left, "Attractions", new[] { (S( 162 ), 0), (S( 487 ), 160), (S( 277 ), 110), (S( 153 ), 240) },
			() => Placed.Select( entry =>
			{
				var info = entry.Definition.Metadata!;
				var ride = Level.Visitors?.RideAt( entry.Root );
				return ((int)(entry.Root.GetInstanceId() & 0x7fffffff), new[]
				{
					Name( info ), Kind( entry.Definition.SubDir ),
					ride != null ? Money( ride.Price ) : info.Usage.InitPricePerUse > 0 ? Money( info.Usage.InitPricePerUse ) : "—",
					Money( info.Upgrades.ElementAtOrDefault( ride?.Upgrade.Level ?? 0 )?.RunningCost ?? 0 ),
				});
			} ).ToList(),
			key => _selected = Placed.FirstOrDefault( entry => (int)(entry.Root.GetInstanceId() & 0x7fffffff) == key ).Root );

		var card = Screen( columns, expand: false, width: 500 );
		var name = Wrapped( "", 28, Colors.White );
		card.AddChild( name );
		var grid = Figures( card );
		OpenTP.Simulation.Visitors.NativeRide? Selected() => _selected is { } root && IsInstanceValid( root )
			? Level.Visitors?.RideAt( root ) : null;
		Figure( grid, T( "Total takings", "Recettes cumulées" ), () => Selected() is { } ride ? Money( ride.Takings ) : NotAvailable, 23 );
		Figure( grid, T( "Unit cost of goods", "Coût unitaire" ), () => Selected()?.Settings.Stall is { Kind: OpenTP.Simulation.Visitors.StallKind.Shop } shop
			? Money( shop.CostOfGoods ) : NotAvailable, 23 );
		foreach ( int caption in new[] { 170, 171, 172, 178 } )
			Figure( grid, S( caption ), () => NotAvailable, 23 );
		card.AddChild( new Control { SizeFlagsVertical = SizeFlags.ExpandFill } );
		card.AddChild( Text( S( 180 ), 23, Yellow ) );
		foreach ( int id in new[] { 181, 182, 183 } )
		{
			var button = Push( $"Adjust{id}", S( id ), null );
			button.Disabled = true;
			card.AddChild( button );
		}
		Live( () => name.Text = _selected is { } root && IsInstanceValid( root ) &&
			Level.ObjectCatalog.Get( root.GetMeta( "dbg_catalog_id", "" ).AsString() )?.Metadata is { } info
			? Name( info ) : Placed.Length == 0 ? S( 161 ) : "—" );
	}

	private static string Name( TpiObjectInfo info ) => UiText.ObjectSign( info.Id )?.Replace( '\n', ' ' ) ?? info.Name;

	private static string Kind( string subDir ) => subDir.ToLowerInvariant() switch
	{
		"rides" => S( 313 ),
		"shops" => S( 315 ),
		"sideshow" => S( 314 ),
		"features" => S( 316 ),
		"facilities" => S( 317 ),
		_ => subDir,
	};
}
