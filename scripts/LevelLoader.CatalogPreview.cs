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

		var localTex = new Dictionary<string, ImageTexture>( texCache, System.StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in LoadAllTexturesFromWad( wadVfsPath ) )
			localTex[kv.Key] = kv.Value;

		LoadWadMeshes( wadVfsPath, localTex, root, $"catalog/{wadName}" );
		return root;
	}

	public string ResolveCategoryDir( string subDir )
	{
		return $"levels/{CurrentLevel}/{subDir}";
	}
}
