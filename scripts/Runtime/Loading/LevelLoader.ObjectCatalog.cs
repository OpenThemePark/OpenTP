using Godot;
using System;
using System.Linq;

/// <summary>
/// Populates <see cref="LevelLoader.ObjectCatalog"/> by scanning the level's
/// category directories and reading each WAD's SAM companion.
/// This replaces the per-open-dialog scan that previously lived in ParkBuildHud.
/// </summary>
public partial class LevelLoader
{
	// The subdirectories scanned for catalog objects, in display order.
	private static readonly string[] CatalogSubDirs =
		{ "rides", "shops", "facilities", "sideshow", "features" };

	private void PopulateCatalog( string levelName )
	{
		_objectCatalog.Clear();

		foreach ( var subDir in CatalogSubDirs )
		{
			var categoryDir = $"levels/{levelName}/{subDir}";
			// Some levels ship "Facilities" with a capital, which Linux tells apart.
			var levelDir = _fs.GetAbsolutePath( $"levels/{levelName}" );
			var absDir = !System.IO.Directory.Exists( levelDir ) ? null : System.IO.Directory.GetDirectories( levelDir )
				.FirstOrDefault( d => string.Equals( System.IO.Path.GetFileName( d ), subDir, StringComparison.OrdinalIgnoreCase ) );
			if ( absDir == null )
				continue;
			categoryDir = $"levels/{levelName}/{System.IO.Path.GetFileName( absDir )}";

			var wadPaths = System.IO.Directory
				.GetFiles( absDir, "*.wad", OpenTP.GameFolders.AnyCase )
				.OrderBy( p => System.IO.Path.GetFileNameWithoutExtension( p ),
				          StringComparer.OrdinalIgnoreCase );

			foreach ( var wadAbsPath in wadPaths )
			{
				var wadName   = System.IO.Path.GetFileNameWithoutExtension( wadAbsPath );
				var wadVfsPath = _fs.GetRelativePath( wadAbsPath ).TrimStart( '/' );
				var samPath   = ResolveCaseInsensitiveCompanionPath(
					$"{categoryDir}/{wadName}", $"{wadName}.sam" );

				if ( !_fs.FileExists( samPath ) )
					continue;

				TpiObjectInfo? info = null;
				try
				{
					info = SamLoader.LoadObject( samPath, subDir );
				}
				catch ( Exception ex )
				{
					GD.PrintErr( $"[ObjectRegistry] SAM error for {subDir}/{wadName}: {ex.Message}" );
				}

				if ( info == null )
					continue;

				_objectCatalog.Register( new TpiGameObject( subDir, wadName, wadVfsPath, info ) );
			}
		}

		GD.Print( $"[ObjectRegistry] {_objectCatalog.Count} objects catalogued for '{levelName}'" );
	}
}
