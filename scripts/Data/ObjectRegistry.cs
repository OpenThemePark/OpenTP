using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Central catalog of all available game objects for the currently loaded level.
/// <para>
/// <b>Base-game objects</b> are registered by <see cref="LevelLoader"/> at load time via
/// a scan of the level's category directories (rides, shops, facilities, etc.).
/// </para>
/// <para>
/// <b>Mod objects</b> call <see cref="Register"/> from their content-pack initializer.
/// They appear automatically in the attract menu and any future placement UI.
/// </para>
/// </summary>
public sealed class ObjectRegistry
{
	// Primary map: id → object (case-insensitive)
	private readonly Dictionary<string, IGameObject> _byId =
		new( System.StringComparer.OrdinalIgnoreCase );

	// Secondary map: subDir → ordered list, preserves registration order within each dir
	private readonly Dictionary<string, List<IGameObject>> _bySubDir =
		new( System.StringComparer.OrdinalIgnoreCase );

	/// <summary>Total number of registered objects.</summary>
	public int Count => _byId.Count;

	// ── Write ─────────────────────────────────────────────────────────────────

	/// <summary>
	/// Register a game object.  If an object with the same <see cref="IGameObject.Id"/>
	/// is already registered it is silently replaced.
	/// </summary>
	public void Register( IGameObject obj )
	{
		_byId[obj.Id] = obj;

		if ( !_bySubDir.TryGetValue( obj.SubDir, out var list ) )
		{
			list = new List<IGameObject>();
			_bySubDir[obj.SubDir] = list;
		}

		var idx = list.FindIndex( o =>
			string.Equals( o.Id, obj.Id, System.StringComparison.OrdinalIgnoreCase ) );
		if ( idx >= 0 )
			list[idx] = obj;
		else
			list.Add( obj );
	}

	/// <summary>Remove all registered objects.  Called by LevelLoader on reload.</summary>
	public void Clear()
	{
		_byId.Clear();
		_bySubDir.Clear();
	}

	// ── Read ──────────────────────────────────────────────────────────────────

	/// <summary>Returns the object with the given id, or null.</summary>
	public IGameObject? Get( string id ) =>
		_byId.TryGetValue( id, out var obj ) ? obj : null;

	/// <summary>Returns all objects in a sub-directory, e.g. "rides".</summary>
	public IEnumerable<IGameObject> GetBySubDir( string subDir ) =>
		_bySubDir.TryGetValue( subDir, out var list )
			? list
			: Enumerable.Empty<IGameObject>();

	/// <summary>Returns all objects of a broad category.</summary>
	public IEnumerable<IGameObject> GetByCategory( ObjectCategory category ) =>
		_byId.Values.Where( o => o.Category == category );

	/// <summary>Returns every registered object.</summary>
	public IEnumerable<IGameObject> GetAll() => _byId.Values;
}
