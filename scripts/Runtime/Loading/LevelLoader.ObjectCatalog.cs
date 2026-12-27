using Godot;
using System;
using System.Linq;
using OpenTP.Simulation.Research;

/// <summary>
/// Populates <see cref="LevelLoader.ObjectCatalog"/> by scanning the level's
/// category directories and reading each WAD's SAM companion.
/// This replaces the per-open-dialog scan that previously lived in ParkBuildHud.
/// </summary>
public partial class LevelLoader
{
	// The subdirectories scanned for catalog objects, in display order.
	private static readonly string[] CatalogSubDirs =
		{ "rides", "shops", "facilities", "sideshow", "features", "upgrades" };

	// World 004ae1c0. The extras belong to the selected ride's list only.
	// Keep their WAD identity outside the general build and duplicate catalogues.
	private readonly System.Collections.Generic.List<IGameObject> _worldStandaloneAddons = [];

	internal IGameObject? WorldStandaloneAddon( int rideId )
	{
		if ( !IsWorldPark || Visitors?.Research.World == null ) return null;
		return _worldStandaloneAddons.FirstOrDefault( item => item.Metadata is { Addon: { } addon } info &&
			addon.UpgradesId == rideId && Visitors.IsAvailable( info ) );
	}

	private void PopulateCatalog( string levelName )
	{
		_objectCatalog.Clear();
		_worldConstructionCatalog = [];
		_worldStandaloneAddons.Clear();
		_worldTrackAddons.Clear();

		var extras = new System.Collections.Generic.List<TpiObjectInfo>();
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
				// Only the stand-alone photo booth has a placement tool so far.
				if ( !IsWorldPark && subDir == "upgrades" && !wadName.Equals( "fotobth", StringComparison.OrdinalIgnoreCase ) )
					continue;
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

				// An attachment is never an independent build-menu choice.
				if ( IsWorldPark && subDir == "upgrades" )
				{
					if ( info is { ResearchCategory: 4, Addon.UpgradesId: > 0 } )
					{
						extras.Add( info );
						if ( info is { Addon.UpgradeType: 1, HasQueue: false, Upgrades.Length: > 0 } &&
							OpenTP.SavedTrackAddon.Supports( levelName, info.Addon.UpgradesId, info.Id ) )
							_worldTrackAddons.Add( new TpiGameObject( subDir, wadName, wadVfsPath, info ) );
						// tp.exe 0046d605..1d chooses track snapping only for type 1.
						// 00529ff5..0052a023 gives type 2 an empty parent handle.
						// The shipped standalone case is zob2, 3502 for 3109.
						if ( info is { Addon.UpgradeType: 2, Bumper.WhichTrackType: 0,
							IsChoosable: false, HasQueue: false, Upgrades.Length: > 0 } )
							_worldStandaloneAddons.Add( new TpiGameObject( subDir, wadName, wadVfsPath, info ) );
					}
					continue;
				}
				if ( info == null || subDir == "upgrades" && info is not { IsPhotoBooth: true, Addon.UpgradeType: 2 } )
					continue;

				_objectCatalog.Register( new TpiGameObject( subDir, wadName, wadVfsPath, info ) );
			}
		}

		if ( IsWorldPark && Staff?.WorldResearch is { } settings && Visitors != null )
		{
			var catalog = _objectCatalog.GetAll().Where( item => item.Metadata != null )
				.DistinctBy( item => item.Metadata!.Id ).ToDictionary( item => item.Metadata!.Id );
			var inventory = catalog.Values.Select( item => item.Metadata! ).Concat( extras ).ToArray();
			// The award uses the definition's original price, even after a reveal.
			_worldConstructionCatalog = inventory.Select( d => (d.Id, d.WhichUiType, d.Usage.GoldenTicketCost) ).ToArray();
			var definitions = inventory.Where( d => d.WhichUiType < 4 && d.ResearchCategory is >= 0 and < WorldResearchBoard.Categories )
				.Select( d => new WorldResearchBoard.Definition( d.Id, d.ResearchCategory, d.ResearchGroup,
					d.Upgrades.ElementAtOrDefault( 0 )?.CostOfResearch ?? 0,
					d.Upgrades.ElementAtOrDefault( 1 )?.CostOfResearch ?? 0,
					d.Upgrades.ElementAtOrDefault( 2 )?.CostOfResearch ?? 0, d.Addon?.UpgradesId ?? 0 ) );
			Visitors.Research.ConfigureWorld( settings, definitions,
				id => catalog.TryGetValue( id, out var item ) && LobbyProgress.TicketPrice( item ) == 0 );
		}

		GD.Print( $"[ObjectRegistry] {_objectCatalog.Count} objects catalogued for '{levelName}'" );
	}

	internal Node3D? PhotoParentOf( Node3D booth ) => _terrainModule.PhotoParentOf( booth );

	// Inc 005957a1..005957c1 passes the selected instance to 00594d80.
	// The upgrade list checks compatibility, availability and the ride's +3a link.
	internal IGameObject? PhotoBoothUpgrade( Node3D ride )
	{
		var definition = _objectCatalog.Get( "upgrades/fotobth" );
		return definition?.Metadata is { } info && _terrainModule.CanAddBooth( ride, info ) &&
			Visitors?.IsAvailable( info ) != false ? definition : null;
	}

	internal bool CanPlacePhotoBooth( Node3D? ride, Vector2I cursor )
	{
		if ( ride == null || PhotoBoothUpgrade( ride )?.Metadata?.Addon is not { } addon ) return false;
		// 0065e30c..0065e4a8, 0065e89e..0065ea2c. Test the cursor before
		// centring the booth. The inclusive upper bound uses origin + size.
		// The building footprint excludes the queue and reserved track cells.
		int d = addon.UpgradeDistance;
		if ( d == 0 ) return true;
		var tiles = ride.GetMeta( "footprint" ).AsGodotArray<Vector2I>();
		return tiles.Count > 0 &&
			cursor.X >= tiles.Min( t => t.X ) - d && cursor.X <= tiles.Max( t => t.X ) + 1 + d &&
			cursor.Y >= tiles.Min( t => t.Y ) - d && cursor.Y <= tiles.Max( t => t.Y ) + 1 + d;
	}

	internal void LinkPhotoBooth( Vector2I booth, Node3D ride )
		=> _terrainModule.LinkPhotoBooth( booth, ride );
}
