using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

public partial class LevelLoader
{
	// Obstacles that leave another object behind, with that object's node.
	private readonly List<(int Obstacle, Node3D Standing, Node3D Cleared)> _replacedObstacles = new();

	private void LoadObstacles( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
	{
		var installed = _categoryInstaller.Install(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "obstacle",
				VisibilityPredicate: o => o?.IsObstacle == true || o?.IsCameraPath == true ) );

		_replacedObstacles.Clear();
		foreach ( var standing in installed )
		{
			if ( standing.ObjectInfo?.Obstacle is not { ReplaceWithId: > 0 } data )
				continue;
			int other = data.ReplaceWithId;
			foreach ( var cleared in installed )
				if ( cleared.ObjectInfo?.Id == other )
					_replacedObstacles.Add( (standing.ObjectInfo.Id, standing.RootNode, cleared.RootNode) );
		}

		ShowObstacleStates();
	}

	/// <summary>One of the two models of a replaced obstacle shows: the lake, or what is left of it.</summary>
	internal void ShowObstacleStates()
	{
		foreach ( var (obstacle, standing, cleared) in _replacedObstacles )
		{
			if ( !IsInstanceValid( standing ) || !IsInstanceValid( cleared ) )
				continue;
			// The standing model stays while it plays its own clearing.
			bool gone = ParkMissions.ObstacleCleared( obstacle, SessionProgress ) &&
				standing.GetNodeOrNull<GodotRideVM>( $"{standing.Name}_rse" )?.HoldingObstacleCamera != true;
			standing.Visible = !gone;
			cleared.Visible = gone;
		}
	}

	private void LoadFeatures( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent, TpiLevelInfo level )
	{
		var installed = _categoryInstaller.Install(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "feature",
				WhichUiTypeFilter: 4 ) );

		// wIntro is a room with a model on its table. Its seaplane feature flies in the
		// room itself, across the intro camera, so it is left out.
		if ( CurrentLevel.Equals( "wIntro", System.StringComparison.OrdinalIgnoreCase ) )
			foreach ( var item in installed.Where( item => item.WadName.Equals( "seaplane", System.StringComparison.OrdinalIgnoreCase ) ).ToList() )
			{
				item.RootNode.GetParent()?.RemoveChild( item.RootNode );
				item.RootNode.QueueFree();
				installed = installed.Where( other => other != item ).ToList();
			}

		if ( TransportAnimationTest )
			foreach ( var item in installed )
				if ( item.WadName.ToLowerInvariant() is "bus" or "heli" or "mono" or "seaplane" or "ferry" )
					item.RootNode.GetNodeOrNull<GodotRideVM>( $"{item.WadName}_rse" )
						?.AddChild( new TransportAnimationLoop { Name = "TransportTestLoop" } );

		// Crossing geometry is authored relative to the park's fixed-item origin.
		// Other world-space scenery can already contain absolute coordinates.
		var origin = ((ILevelLoadInstallerHost)this).EngineOffsetsToLocalOrigin(
			level.FixedItemOriginX, level.FixedItemOriginY );
		if ( origin == Vector3.Zero )
			return;
		foreach ( var item in installed )
		{
			if ( item.ObjectInfo is not { DontApplyOffset: true, HasEngineMapOffsetOverride: false, MapOffsetX: 0, MapOffsetY: 0 } )
				continue;
			var vm = item.RootNode.GetNodeOrNull<GodotRideVM>( $"{item.WadName}_rse" );
			if ( vm?.HasVar( "VAR_CROSSINGSTAT" ) == true )
				item.RootNode.Position = origin;
		}
	}

	private void LoadRides( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "ride",
				SpecialOnly: true ) );

	private void LoadShops( string vfsBase, Dictionary<string, ImageTexture> terrainTex, Node3D parent )
		=> InstallCategory(
			new LevelCategoryInstallRequest(
				VfsBase: vfsBase,
				TerrainTextures: terrainTex,
				Parent: parent,
				Label: "shop",
				SpecialOnly: true ) );

	private void InstallCategory( LevelCategoryInstallRequest request )
	{
		_categoryInstaller.Install( request );
	}

	internal OpenTP.RseFile? LoadWorldRideDoors( string resource, string script )
		=> TryLoadRseFile( ResolveCaseInsensitiveCompanionPath( resource + ".wad", script ), resource );

	private OpenTP.RseFile? TryLoadRseFile( string rsePath, string wadName )
	{
		if ( string.IsNullOrEmpty( rsePath ) || !_fs.FileExists( rsePath ) )
			return null;

		try
		{
			return new OpenTP.RseFile( new System.IO.MemoryStream( _fs.ReadAllBytes( rsePath ) ) );
		}
		catch ( Exception ex )
		{
			GD.Print( $"[LevelLoader] RSE parse error for {wadName}: {ex.Message}" );
			return null;
		}
	}

	private OpenTP.HmpFile? TryLoadHmpFile( string hmpPath, string wadName )
	{
		if ( string.IsNullOrEmpty( hmpPath ) || !_fs.FileExists( hmpPath ) )
			return null;

		try
		{
			return new OpenTP.HmpFile( new System.IO.MemoryStream( _fs.ReadAllBytes( hmpPath ) ) );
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
