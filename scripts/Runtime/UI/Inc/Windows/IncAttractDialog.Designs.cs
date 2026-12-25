using Godot;
using System.Collections.Generic;

// A track ride's line builds its track by hand; the lines under it are the player's saved
// designs, each built as it is.
public sealed partial class IncAttractDialog : Control
{
	private string? _selectedDesign;

	private void AddDesignLines( Tree tree, TreeItem ride, int entryIndex, int objectId )
	{
		foreach ( var design in _loader.CoasterDesignsFor( objectId ) )
		{
			var line = tree.CreateItem( ride );
			line.SetText( 0, "↳ " + design.Name );
			line.SetText( 1, design.Cost.ToString( "N0" ) );
			line.SetMetadata( 0, entryIndex );
			line.SetMetadata( 1, design.File );
		}
	}

	/// <summary>The window's own place button, for the headless test.</summary>
	public void ConfirmPlacement() => OnPlacePressed();

	private void ChooseTrack( CatalogEntry entry )
	{
		int id = entry.Definition.Metadata?.Id ?? -1;
		_loader.ChosenCoasterDesign = _selectedDesign;
		_loader.BuildOwnTrack = _selectedDesign == null && id > 0 && _loader.IsTrackRide( id );
	}
}
