using Godot;
using System.Collections.Generic;

internal sealed class LevelCategoryInstaller
{
	private readonly ILevelLoadInstallerHost _host;
	private readonly LevelWadInstaller _wadInstaller;

	public LevelCategoryInstaller( ILevelLoadInstallerHost host, LevelWadInstaller wadInstaller )
	{
		_host = host;
		_wadInstaller = wadInstaller;
	}

	public List<InstalledLevelWad> Install( LevelCategoryInstallRequest request )
	{
		var installed = new List<InstalledLevelWad>();
		var absDir = _host.FileSystem.GetAbsolutePath( request.VfsBase );
		if ( !System.IO.Directory.Exists( absDir ) )
		{
			GD.Print( $"[LevelLoader] No {request.Label} dir at {request.VfsBase}" );
			return installed;
		}

		foreach ( var wadAbsPath in System.IO.Directory.GetFiles( absDir, "*.wad" ) )
		{
			var installedWad = _wadInstaller.Install(
				new LevelWadInstallRequest(
					WadAbsolutePath: wadAbsPath,
					VfsBase: request.VfsBase,
					TerrainTextures: request.TerrainTextures,
					Parent: request.Parent,
					Label: request.Label,
					SpecialOnly: request.SpecialOnly,
					WhichUiTypeFilter: request.WhichUiTypeFilter,
					UseRseControl: request.UseRseControl,
					VisibilityPredicate: request.VisibilityPredicate ) );
			if ( installedWad != null )
				installed.Add( installedWad );
		}

		return installed;
	}
}
