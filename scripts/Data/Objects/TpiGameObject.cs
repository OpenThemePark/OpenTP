/// <summary>
/// Base-game implementation of <see cref="IGameObject"/>,
/// backed by a TPI WAD + SAM pair discovered in the level's VFS directories.
/// </summary>
public sealed class TpiGameObject : IGameObject
{
	public string          Id       { get; }
	public ObjectCategory  Category { get; }
	public string          WadPath  { get; }
	public string          SubDir   { get; }
	public string          WadName  { get; }
	public TpiObjectInfo?  Metadata { get; }
	public string?         SourceMod => null;

	public TpiGameObject(
		string        subDir,
		string        wadName,
		string        wadVfsPath,
		TpiObjectInfo? metadata )
	{
		SubDir   = subDir;
		WadName  = wadName;
		WadPath  = wadVfsPath;
		Metadata = metadata;
		Category = DeriveCategory( subDir, metadata );
		Id       = $"{subDir}/{wadName}";
	}

	private static ObjectCategory DeriveCategory( string subDir, TpiObjectInfo? info )
	{
		// Obstacle flag takes precedence over directory name.
		if ( info?.IsObstacle == true )
			return ObjectCategory.Obstacle;
		if ( info?.IsPhotoBooth == true )
			return ObjectCategory.Shop;

		return subDir switch
		{
			"rides"      => ObjectCategory.Ride,
			"shops"      => ObjectCategory.Shop,
			"facilities" => ObjectCategory.Facility,
			"sideshow"   => ObjectCategory.Sideshow,
			"features"   => ObjectCategory.Feature,
			_            => ObjectCategory.Unknown,
		};
	}
}
