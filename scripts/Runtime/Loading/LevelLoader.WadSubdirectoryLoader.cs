using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private void LoadHoardings( string wadVfsPath, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
	{
		var localTex = new Dictionary<string, ImageTexture>( terrainTex, StringComparer.OrdinalIgnoreCase );
		foreach ( var kv in LoadTextureDir( $"{wadVfsPath}/textures" ) )
			localTex[kv.Key] = kv.Value;
		LoadWadMeshes( wadVfsPath, localTex, parent, "hoardings", spawnedModels: _terrainModels );
	}

	private void LoadObstacles( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "obstacle",
				VisibilityPredicate: o => o?.IsObstacle == true || o?.IsCameraPath == true ) );

	private void LoadFeatures( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "feature",
				VisibilityPredicate: o => o?.IsOutsideFeature == true || o?.WhichUiType == 4 || o?.Name.Contains( "Gates" ) == true || o?.IsCameraPath == true ) );

	private void LoadRides( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "ride",
				SpecialOnly: true,
				UseRseControl: false ) );

	private void LoadShops( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "shop",
				SpecialOnly: true,
				UseRseControl: true ) );

	private void InstallCategory( LevelCategoryInstallRequest request )
	{
		_categoryInstaller.Install( request );
	}

	private OpenTPW.RseFile? TryLoadRseFile( string rsePath, string wadName )
	{
		if ( string.IsNullOrEmpty( rsePath ) || !_fs.FileExists( rsePath ) )
			return null;

		try
		{
			return new OpenTPW.RseFile( new System.IO.MemoryStream( _fs.ReadAllBytes( rsePath ) ) );
		}
		catch ( Exception ex )
		{
			GD.Print( $"[LevelLoader] RSE parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private OpenTPW.HmpFile? TryLoadHmpFile( string hmpPath, string wadName )
	{
		if ( string.IsNullOrEmpty( hmpPath ) || !_fs.FileExists( hmpPath ) )
			return null;

		try
		{
			return new OpenTPW.HmpFile( new System.IO.MemoryStream( _fs.ReadAllBytes( hmpPath ) ) );
		}
		catch ( Exception ex )
		{
			GD.Print( $"[LevelLoader] HMP parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private string ResolveCaseInsensitiveCompanionPath( string vfsDirectory, string fileName )
	{
		var directPath = $"{vfsDirectory}/{fileName}";
		if ( _fs.FileExists( directPath ) )
			return directPath;

		var absDirectory = _fs.GetAbsolutePath( vfsDirectory );
		if ( !System.IO.Directory.Exists( absDirectory ) )
			return directPath;

		var match = System.IO.Directory
			.EnumerateFiles( absDirectory )
			.FirstOrDefault( path =>
				string.Equals( System.IO.Path.GetFileName( path ), fileName, StringComparison.OrdinalIgnoreCase ) );
		if ( match == null )
			return directPath;

		return _fs.GetRelativePath( match ).TrimStart( '/' );
	}
}
