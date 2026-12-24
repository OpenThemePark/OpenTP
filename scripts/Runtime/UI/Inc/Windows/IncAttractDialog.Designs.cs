using Godot;
using System.Collections.Generic;

// A track ride is bought with one of the player's saved designs, or as its station alone.
public sealed partial class IncAttractDialog
{
	private Button _designButton = null!;
	private IReadOnlyList<LevelLoader.CoasterDesign> _designs = [];
	private int _designOf = -1, _design;

	private void UpdateDesignButton()
	{
		int id = _currentSelection?.Definition.Metadata?.Id ?? -1;
		if ( id != _designOf )
		{
			_designOf = id;
			_designs = id > 0 ? _loader.CoasterDesignsFor( id ) : [];
			_design = 0;
		}
		_designButton.Visible = _designs.Count > 0;
		if ( _designs.Count == 0 )
			return;
		bool french = GameOptions.Language == GameLanguage.French;
		_designButton.Text = _design < _designs.Count
			? $"{(french ? "Circuit" : "Track")} {_design + 1}/{_designs.Count} : {_designs[_design].Name}"
			: french ? "Gare seule, sans circuit" : "Station only, no track";
	}

	/// <summary>The window's own place button, for the headless test.</summary>
	public void ConfirmPlacement() => OnPlacePressed();

	private void NextDesign()
	{
		_design = (_design + 1) % (_designs.Count + 1);
		UpdateDesignButton();
	}

	private string? SelectedDesign => _design < _designs.Count ? _designs[_design].File : null;
}
