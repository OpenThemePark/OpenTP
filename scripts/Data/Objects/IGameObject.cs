/// <summary>
/// Immutable definition of a single TPI game object (ride, shop, feature, etc.).
/// Separates object identity from any placed instance in the world.
/// Mods implement this interface to introduce custom content — register via
/// <see cref="ObjectRegistry.Register"/>.
/// </summary>
public interface IGameObject
{
	/// <summary>
	/// Globally unique identifier.
	/// Base-game objects: "rides/walrus", "shops/chips".
	/// Mod objects: "mods/mythpak/kraken".
	/// </summary>
	string Id { get; }

	ObjectCategory Category { get; }

	/// <summary>
	/// VFS-relative path to the .wad archive,
	/// e.g. "levels/science/rides/walrus.wad".
	/// </summary>
	string WadPath { get; }

	/// <summary>Directory sub-category: "rides", "shops", "features", etc.</summary>
	string SubDir { get; }

	/// <summary>WAD base name without extension, e.g. "walrus".</summary>
	string WadName { get; }

	/// <summary>
	/// SAM-parsed metadata. Null only when the WAD ships without a .sam companion.
	/// </summary>
	TpiObjectInfo? Metadata { get; }

	/// <summary>Null for base-game objects; mod identifier for modded content.</summary>
	string? SourceMod { get; }

	/// <summary>Display name: Metadata.Name when available, otherwise WadName.</summary>
	string DisplayName => string.IsNullOrWhiteSpace( Metadata?.Name ) ? WadName : Metadata!.Name;
}
