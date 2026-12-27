using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTP;
using OpenTP.Simulation.Staff;

public partial class LevelLoader
{
	// An explicit selection must never fall back to another profile's autosave.
	private bool _explicitSession;
	private ParkSnapshot? _selectedSave;
	private string? _selectedPath;
	internal string? PlayerName { get; private set; }
	// What a save holds is already standing: no construction is played for it.
	private bool _placingBuilt;

	/// <summary>Whether the running park belongs to a campaign; otherwise it is free play.</summary>
	internal bool Campaign { get; private set; }

	// The lobby and the intro office lead to campaign parks; the title screen leaves them.
	private void TrackSaveMode( string level )
	{
		if ( level.Equals( "menu", StringComparison.OrdinalIgnoreCase ) )
		{
			Campaign = false;
			PlayerName = null;
		}
		else if ( level.Equals( "lobby", StringComparison.OrdinalIgnoreCase ) || level.Equals( "wIntro", StringComparison.OrdinalIgnoreCase ) )
			Campaign = true;
	}

	/// <summary>Free play parks belong to no player.</summary>
	internal const string FreeSaveFolder = "_free";

	/// <summary>OpenTP's own saves; the original game folder is never written.</summary>
	internal static string SaveRoot => ProjectSettings.GlobalizePath( "user://saves" );

	internal static string SaveDirectory( string player )
	{
		var safe = string.Concat( player.Split( Path.GetInvalidFileNameChars() ) ).Trim( ' ', '.' );
		return Path.Combine( SaveRoot, safe.Length == 0 ? "OpenTP" : safe );
	}

	/// <summary>Reads an original TPWS or an OpenTP save, or null when the file cannot be read.</summary>
	internal static ParkSnapshot? ReadSave( string path )
	{
		try
		{
			return path.EndsWith( ParkSnapshot.Extension, StringComparison.OrdinalIgnoreCase )
				? ParkSnapshot.FromJson( File.ReadAllText( path ) )
				: TpwsParkReader.Read( new TpwsSaveFile( path ) );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[Save] '{path}' could not be read: {ex.Message}" );
			return null;
		}
	}

	internal void EnterFromFiles( string? player, string level, string? path, ParkSnapshot? save, bool campaign = true )
	{
		_explicitSession = true;
		Campaign = campaign;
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
		// A chosen save is applied whole, once the catalogue exists.
		if ( _explicitSession )
			return;
		string? tpwsPath = TryFindLatestLevelSavePath();
		if ( string.IsNullOrEmpty( tpwsPath ) )
			return;

		try
		{
			var save = new TpwsSaveFile( tpwsPath );
			var pathCoords = TpwsParkReader.Read( save ).Paths.Select( Grid ).ToList();
			int appliedPaths = _terrainModule.PlacePathTiles( pathCoords );
			_clockModule.SetRawSaveClockValue( save.Clock.RawValue );
			GD.Print( $"[LevelLoader] Save restore '{Path.GetFileName( tpwsPath )}': applied {appliedPaths}/{pathCoords.Count} path tile(s)" );
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[LevelLoader] Save restore skipped for '{CurrentLevel}': {ex.Message}" );
		}
	}

	private void ApplySelectedSave()
	{
		var save = _selectedSave;
		_selectedSave = null;
		if ( save == null || !string.Equals( save.Level, CurrentLevel, StringComparison.OrdinalIgnoreCase ) )
		{
			if ( save != null )
				GD.PrintErr( $"[Save] '{_selectedPath}' belongs to '{save.Level}', not '{CurrentLevel}'" );
			return;
		}

		// First, so that construction dates are those of the saved day.
		Calendar.Restore( save.Turn );
		RestoreAccount( save.Account );

		var paths = save.Paths.Select( Grid ).ToList();
		_terrainModule.UnlockRestoredTiles( paths.Concat( save.Objects.SelectMany( o => o.Queue ).Select( Grid ) ) );

		var byType = new Dictionary<int, IGameObject>();
		foreach ( var definition in _objectCatalog.GetAll() )
			if ( definition.Metadata is { } info )
				byType.TryAdd( info.Id, definition );

		int placed = 0, skipped = 0;
		var queued = new List<(Vector2I Anchor, SavedObject Saved, HashSet<Vector2I> Footprint)>();
		foreach ( var saved in save.Objects )
		{
			// 1700-1799 are the level's obstacles, installed with it rather than catalogued.
			if ( saved.TypeId is >= 1700 and < 1800 )
				continue;
			if ( !byType.TryGetValue( saved.TypeId, out var definition ) )
			{
				skipped++;
				GD.Print( $"[Save] no catalogue object with Info.Id {saved.TypeId}" );
				continue;
			}
			// Fixed structures are part of the level and already installed.
			if ( definition.Metadata!.IsSpecial || definition.Metadata.WhichUiType == 4 )
				continue;

			if ( RestoreObject( definition, saved ) is not { } restored )
			{
				skipped++;
				GD.Print( $"[Save] '{definition.Id}' could not be put back at {saved.TopLeft.X},{saved.TopLeft.Y}" );
				continue;
			}
			placed++;
			if ( saved.Queue.Count > 0 )
				queued.Add( (restored.Anchor, saved, restored.Footprint) );
		}

		var savedPaths = paths.ToHashSet();
		var exitLinks = new List<TerrainPathPlacement>();
		var unjoined = new HashSet<Vector2I>();
		foreach ( var (anchor, saved, footprint) in queued )
		{
			if ( saved.QueueOpen ) unjoined.Add( anchor );
			Vector2I? exit = null;
			if ( saved.Exit is { } door )
				foreach ( var direction in PathDirections )
				{
					// The path stub outside the exit door, linked back to it.
					var stub = Grid( door ) + (Grid( door ) - ParkTerrainRuntime.NeighbourTile( Grid( door ), direction ));
					if ( footprint.Contains( stub ) || !savedPaths.Contains( stub ) ||
						ParkTerrainRuntime.NeighbourTile( stub, direction ) != Grid( door ) )
						continue;
					exit = stub;
					exitLinks.Add( new TerrainPathPlacement( stub, TerrainPathTileKind.Normal, direction ) );
					break;
				}

			if ( saved.Entrance is not { } entrance ||
				!_terrainModule.StartQueue( anchor, Grid( saved.Queue[0] ), Grid( entrance ), exit ) )
			{
				GD.Print( $"[Save] queue of the ride at {anchor} could not be put back" );
				continue;
			}
			if ( saved.Queue.Count > 1 )
				_terrainModule.LayQueue( anchor, saved.Queue.Select( Grid ).ToList() );
		}

		_terrainModule.PlacePathTiles( paths );
		_terrainModule.PlacePathTiles( exitLinks );
		_terrainModule.TryConnectQueues( paths, unjoined );

		int staff = save.Staff.Count( RestoreStaff );
		GD.Print( $"[Save] '{Path.GetFileName( _selectedPath )}': {paths.Count} path tiles, {placed} objects " +
			$"({skipped} skipped), {queued.Count} queues, {staff}/{save.Staff.Count} staff, turn {save.Turn}, cash {Finance?.Balance}" );
	}

	private static readonly TerrainPathConnectionFlags[] PathDirections =
		[TerrainPathConnectionFlags.North, TerrainPathConnectionFlags.East,
		 TerrainPathConnectionFlags.South, TerrainPathConnectionFlags.West];

	private static Vector2I Grid( SavedTile tile ) => new( tile.X, tile.Y );
	private static SavedTile Saved( Vector2I tile ) => new( tile.X, tile.Y );

	private void RestoreAccount( SavedAccount saved )
	{
		if ( Finance is not { } finance )
			return;
		finance.Account.Restore( saved.Balance, saved.AdmissionFee, saved.LastBalance, saved.TurnEnteredRed, saved.ProfitThisYear );
		for ( int i = 0; i < Math.Min( saved.Loans.Count, finance.Account.Loans.Count ); i++ )
		{
			var (from, to) = (saved.Loans[i], finance.Account.Loans[i]);
			to.Available = from.Available;
			to.Amount = from.Amount;
			to.AprPercent = from.AprPercent;
			to.RepaymentPeriod = from.RepaymentPeriod;
			to.MonthlyRepayment = from.MonthlyRepayment;
			to.Bought = from.Bought;
			to.MonthsRepaid = from.MonthsRepaid;
			to.LenderNameIndex = from.LenderNameIndex;
		}
	}

	// The original counts its quarter turns the other way round from PlacementTurns.
	internal static int TurnsOfAngle( int angle ) => (4 - angle / 90) % 4;
	internal static int AngleOfTurns( int turns ) => (4 - turns) % 4 * 90;

	// The save gives the tile of the shape's origin; the placement API wants the cursor tile.
	private (Vector2I Anchor, HashSet<Vector2I> Footprint)? RestoreObject( IGameObject definition, SavedObject saved )
	{
		var metadata = definition.Metadata!.Turned( TurnsOfAngle( saved.Angle ) );
		var origin = PlacementValidator.ShapeOrigin( metadata );
		var tile = Grid( saved.TopLeft ) - new Vector2I( origin.X, origin.Y );
		var tiles = PlacementValidator.GetPlacedShapeCells( metadata, tile.X, tile.Y )
			.Select( c => new Vector2I( c.TileX, c.TileY ) ).ToHashSet();

		_terrainModule.UnlockRestoredTiles( tiles, building: true );
		if ( !_terrainModule.CanPlaceObject( metadata, tile.X, tile.Y ) )
			return null;
		var rotated = new TpiGameObject( definition.SubDir, definition.WadName, definition.WadPath, metadata );
		_placingBuilt = true;
		var root = SpawnPlacedCatalogObject( rotated, tile );
		_placingBuilt = false;
		if ( root == null )
			return null;
		if ( !_terrainModule.PlaceObjectFootprint( metadata, tile.X, tile.Y ) )
		{
			root.QueueFree();
			return null;
		}
		_terrainModule.RegisterPlacedObject( root, metadata, tile.X, tile.Y );
		RestoreTrack( root, metadata.Id, tile, saved.Track );
		return (tile, tiles);
	}

	private bool RestoreStaff( SavedStaff saved )
	{
		if ( Staff is not { } staff || !Enum.TryParse<SimulationStaffRole>( saved.Role, out var role ) ||
			!_terrainModule.TryGetTerrainTileWorldCenter( saved.Tile.X, saved.Tile.Y, out var centre ) ||
			staff.SpritePath( role, saved.SpriteVariant ) is not { } sprite )
			return false;
		var node = CreateStaffSprite( sprite, centre );
		staff.Restore( role, saved.Name, saved.MonthlyWage, saved.Experience, saved.AgencyTier, saved.SpriteVariant,
			Grid( saved.Tile ), node );
		return true;
	}

	/// <summary>Stands an employee in the park.</summary>
	internal TpiSpriteNode CreateStaffSprite( string sprite, Godot.Vector3 centre )
	{
		var root = GetNodeOrNull<Node3D>( "park_staff" );
		if ( root == null )
		{
			root = new Node3D { Name = "park_staff" };
			AddChild( root );
		}
		// Standing frame only: the animation table of the .esp files is not read yet.
		var node = new TpiSpriteNode { Name = $"staff_{root.GetChildCount()}" };
		root.AddChild( node );
		node.LoadFromVfs( sprite );
		node.AddChild( ParkLighting.CreateBlobShadow() );
		node.GlobalPosition = centre;
		return node;
	}

	/// <summary>The running park as a save, or null outside a playable park.</summary>
	internal ParkSnapshot? CaptureSave()
	{
		if ( Finance is not { } finance )
			return null;
		var account = finance.Account;
		var save = new ParkSnapshot
		{
			Level = CurrentLevel,
			Turn = Calendar.Turn,
			Account = new SavedAccount
			{
				Balance = account.Balance,
				AdmissionFee = account.AdmissionFee,
				LastBalance = account.LastBalance,
				TurnEnteredRed = account.TurnEnteredRed,
				ProfitThisYear = account.ProfitThisYear,
				Loans = account.Loans.Select( l => new SavedLoan( l.Available, l.Amount, l.AprPercent, l.RepaymentPeriod,
					l.MonthlyRepayment, l.Bought, l.MonthsRepaid, l.LenderNameIndex ) ).ToList(),
			},
		};
		_terrainModule.CaptureSave( save );
		foreach ( var member in Staff?.Members ?? [] )
			save.Staff.Add( new SavedStaff
			{
				Role = member.Role.ToString(),
				Name = member.Name,
				MonthlyWage = member.MonthlyWage,
				Experience = member.Experience,
				AgencyTier = member.AgencyTier,
				SpriteVariant = member.SpriteVariant,
				Tile = Saved( member.Tile ),
			} );
		return save;
	}

	// The intro office has no park to come back to.
	internal bool CanSave => Finance != null && CurrentLevel != "wIntro";

	/// <summary>Where a save of this name would go for the running park, or null for an empty name.</summary>
	internal string? SavePathFor( string name )
	{
		var safe = string.Concat( name.Split( Path.GetInvalidFileNameChars() ) ).Trim( ' ', '.' );
		if ( safe.Length == 0 )
			return null;
		var folder = SaveDirectory( Campaign ? PlayerName ?? "OpenTP" : FreeSaveFolder );
		return Path.Combine( folder, CurrentLevel.ToLowerInvariant(), safe + ParkSnapshot.Extension );
	}

	/// <summary>Writes the running park as an OpenTP save, replacing one of the same name.</summary>
	internal bool SaveGame( string name )
	{
		if ( !CanSave || SavePathFor( name ) is not { } path || CaptureSave() is not { } save )
			return false;
		try
		{
			Directory.CreateDirectory( Path.GetDirectoryName( path )! );
			File.WriteAllText( path, save.ToJson() );
			GD.Print( $"[Save] written '{path}'" );
			return true;
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			GD.PrintErr( $"[Save] not written: {ex.Message}" );
			return false;
		}
	}

	private string? TryFindLatestLevelSavePath()
	{
		if ( string.IsNullOrWhiteSpace( CurrentLevel ) ||
			GameData.DataDirectory( GameFolders.TitleOfLevel( CurrentLevel ) ) is not { } dataRoot )
			return null;

		string usersRoot = GameFolders.Resolve( Path.GetDirectoryName( dataRoot )!, "save/users" );
		if ( !Directory.Exists( usersRoot ) )
			return null;

		var candidates = new List<string>();
		foreach ( var userDir in Directory.GetDirectories( usersRoot ) )
		{
			string levelDir = GameFolders.Child( userDir, CurrentLevel );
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
