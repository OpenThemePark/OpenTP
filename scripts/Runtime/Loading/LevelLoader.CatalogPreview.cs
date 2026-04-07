using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	public Node3D BuildCatalogPreviewNode( string subDir, string wadName )
	{
		var root = new Node3D { Name = $"{wadName}_preview" };
		if ( _fs == null || string.IsNullOrWhiteSpace( CurrentLevel ) )
			return root;

		var terrainBase = $"levels/{CurrentLevel}/terrain.wad";
		var texCache = BuildTerrainTextureCache( CurrentLevel, terrainBase );
		var wadVfsPath = $"{ResolveCategoryDir( subDir )}/{wadName}.wad";

		var wadOwnTex = LoadAllTexturesFromWad( wadVfsPath );
		var wadTexNames = new System.Collections.Generic.HashSet<string>( wadOwnTex.Keys, System.StringComparer.OrdinalIgnoreCase );
		var localTex = new Dictionary<string, ImageTexture>( texCache, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in wadOwnTex )
			localTex[kv.Key] = kv.Value;
		var samPath = ResolveCaseInsensitiveCompanionPath( $"{ResolveCategoryDir( subDir )}/{wadName}", $"{wadName}.sam" );
		var objectInfo = _fs.FileExists( samPath ) ? SamLoader.LoadObject( samPath, subDir ) : null;

		var rsePath = ResolveCaseInsensitiveCompanionPath( wadVfsPath, $"{wadName}.RSE" );
		bool hasRse = _fs.FileExists( rsePath );

		// Load all meshes (not just first) for animation data; enable texture animations always
		LoadWadMeshes( wadVfsPath, localTex, root, $"catalog/{wadName}", 
			firstOnly: false,
			texAnimEnabled: true,
			wadTexNames: wadTexNames,
			supplementalMeshNames: objectInfo?.SupplementalMeshes,
			catalogMode: true );
		return root;
	}

	public string ResolveCategoryDir( string subDir )
	{
		return $"levels/{CurrentLevel}/{subDir}";
	}
}
