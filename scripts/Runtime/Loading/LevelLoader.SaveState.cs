using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using OpenTP;

public partial class LevelLoader
{
	// An explicit selection must never fall back to another profile's autosave.
	private bool _explicitSession;
	private TpwsSaveFile? _selectedSave;
	private string? _selectedPath;
	internal string? PlayerName { get; private set; }

	internal void EnterFromFiles( string player, string level, string? path, TpwsSaveFile? save )
	{
		_explicitSession = true;
		PlayerName = player;
		_selectedPath = path;
		_selectedSave = save;
		LevelName = level;
		Reload( level );
		if ( GetParent().GetNodeOrNull<ParkCamera>( "Camera" ) is {} camera )
			camera.SetParkBounds( ParkWorldBounds, ParkEntranceWorld );
	}

	private void TryApplyDiscoveredSaveState()
	{
		if ( _explicitSession )
		{
			if ( _selectedPath != null && _selectedSave != null &&
				string.Equals( Path.GetFileName( Path.GetDirectoryName( _selectedPath ) ), CurrentLevel, StringComparison.OrdinalIgnoreCase ) )
				ApplyTpwsSaveState( _selectedSave, _selectedPath );
			_selectedSave = null;
			return;
		}
		string? tpwsPath = TryFindLatestLevelSavePath();
		if ( string.IsNullOrEmpty( tpwsPath ) )
			return;

		try
		{
			var save = new TpwsSaveFile( tpwsPath );
			ApplyTpwsSaveState( save, tpwsPath );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[LevelLoader] Save restore skipped for '{CurrentLevel}': {ex.Message}" );
		}
	}

	private void ApplyTpwsSaveState( TpwsSaveFile save, string sourcePath )
	{
		var pathCoords = new List<Vector2I>( save.PathTiles.Count );
		foreach ( var (x, y) in save.PathTiles )
			pathCoords.Add( new Vector2I( x, y ) );

		int appliedPaths = _terrainModule.PlacePathTiles( pathCoords );
		_clockModule.SetRawSaveClockValue( save.Clock.RawValue );

		GD.Print(
			$"[LevelLoader] Save restore '{Path.GetFileName( sourcePath )}': " +
			$"applied {appliedPaths}/{save.PathTiles.Count} path tile(s), " +
			$"clockRaw={( save.Clock.RawValue.HasValue ? $"0x{save.Clock.RawValue.Value:X8}" : "(none)" )}" );
	}

	private string? TryFindLatestLevelSavePath()
	{
		if ( _fs.MountedRoots.Count == 0 || string.IsNullOrWhiteSpace( CurrentLevel ) )
			return null;

		string dataRoot = _fs.MountedRoots[0];
		string usersRoot = Path.GetFullPath( Path.Combine( dataRoot, "..", "save", "users" ) );
		if ( !Directory.Exists( usersRoot ) )
			return null;

		var candidates = new List<string>();
		foreach ( var userDir in Directory.GetDirectories( usersRoot ) )
		{
			string levelDir = Path.Combine( userDir, CurrentLevel );
			if ( !Directory.Exists( levelDir ) )
				continue;

			candidates.AddRange( Directory.GetFiles( levelDir, "*.TPWS", SearchOption.TopDirectoryOnly ) );
			candidates.AddRange( Directory.GetFiles( levelDir, "*.tpws", SearchOption.TopDirectoryOnly ) );
		}

		if ( candidates.Count == 0 )
			return null;

		return candidates
			.OrderByDescending( path => string.Equals( Path.GetFileName( path ), "autosave.TPWS", StringComparison.OrdinalIgnoreCase ) )
			.ThenByDescending( path => File.GetLastWriteTimeUtc( path ) )
			.FirstOrDefault();
	}
}
