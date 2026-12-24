using Godot;

/// <summary>
/// Putting a hired candidate into the park. The candidate stays in the pool while it hangs on
/// the cursor and leaves it only once placed (Staff_ClearCandidateSelection, 006319e0).
/// Hiring costs nothing: no staff path calls Finance_Withdraw.
/// </summary>
public partial class ParkCursorController
{
	private int? _pendingStaffSlot;

	public bool BeginStaffPlacement( int slot )
	{
		SetTool( TerrainCursorTool.Pointer );
		if ( _context.Loader.Staff is not { } staff || !staff.Pool.Select( slot ) )
			return false;
		_pendingStaffSlot = slot;
		return true;
	}

	private void CancelStaffPlacement()
	{
		if ( _pendingStaffSlot == null )
			return;
		_pendingStaffSlot = null;
		_context.Loader.Staff?.Pool.ClearSelection( placed: false );
		HidePreview();
	}

	private void HandleStaffPlacementClick( Vector2I tile )
	{
		if ( _context.Loader.Staff is not { } staff || _pendingStaffSlot is not { } index )
			return;
		var slot = staff.Pool.Slots[index];
		// A reload gives the park a new pool in which nothing is held.
		if ( !slot.Active || !slot.Held )
		{
			_pendingStaffSlot = null;
			return;
		}
		if ( !_context.Terrain.CanStandStaff( tile ) ||
			 !_context.Terrain.TryGetTerrainTileWorldCenter( tile.X, tile.Y, out var centre ) ||
			 staff.SpritePath( slot.Candidate ) is not { } sprite )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error );
			return;
		}

		var node = _context.Loader.CreateStaffSprite( sprite, centre );
		staff.Hire( slot, tile, node );
		_pendingStaffSlot = null;
		HidePreview();
		UpdateCursor( isPlacementValid: true );
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.Button );
	}
}
