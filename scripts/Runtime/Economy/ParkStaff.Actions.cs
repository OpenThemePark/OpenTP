using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What the staff screens do to employees: dismissal and patrol areas.</summary>
public sealed partial class ParkStaff
{
	private readonly Dictionary<ushort, Rect2I> _patrols = new();

	/// <summary>Takes an employee out of the park; their wage stops with them.</summary>
	public bool Fire( ushort entityId )
	{
		if ( _members.FirstOrDefault( member => member.EntityId == entityId ) is not { } member )
			return false;
		_members.Remove( member );
		_patrols.Remove( entityId );
		if ( GodotObject.IsInstanceValid( member.Node ) )
			member.Node.QueueFree();
		return true;
	}

	/// <summary>
	/// The patrol rectangle of an employee in map tiles, both corners included (native
	/// +0x24c..+0x258), or null for the whole park. Kept for the session only.
	/// </summary>
	public Rect2I? PatrolOf( ushort entityId ) => _patrols.TryGetValue( entityId, out var area ) ? area : null;

	public void SetPatrol( ushort entityId, Rect2I? area )
	{
		if ( area is { } rect )
			_patrols[entityId] = rect;
		else
			_patrols.Remove( entityId );
	}
}
