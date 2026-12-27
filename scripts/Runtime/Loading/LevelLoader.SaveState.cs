using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTP;
using OpenTP.Simulation.Staff;
using OpenTP.Simulation.Visitors;

public partial class LevelLoader
{
	// An explicit selection must never fall back to another profile's autosave.
	private bool _explicitSession;
	private ParkSnapshot? _selectedSave;
	// Shared by the parks of this session. A travel checkpoint only restores
	// the destination park, never an older copy of the player's progress.
	internal ConfigFile? SessionProgress { get; private set; }
	public uint ParkTurn => Calendar.Turn;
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
			SessionProgress = null;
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
			var save = path.EndsWith( ParkSnapshot.Extension, StringComparison.OrdinalIgnoreCase )
				? ParkSnapshot.FromJson( File.ReadAllText( path ) )
				: TpwsParkReader.Read( new TpwsSaveFile( path ) );
			if ( save.Level.Equals( "science", StringComparison.OrdinalIgnoreCase ) &&
				save.Objects.Any( obj => obj.TypeId == 1170 ) && ScienceAngleLibrary() == null )
				throw new InvalidDataException( "This Science save requires High Flyer support." );
			if ( save.VisitorState is { } visitors )
			{
				ParkVisitors.ValidateCheckpoint( visitors );
				if ( visitors.TryGetProperty( "Rides", out var rides ) && rides.EnumerateArray().Any( ride =>
					ride.TryGetProperty( "Script", out var script ) && script.ValueKind == System.Text.Json.JsonValueKind.Object &&
					script.TryGetProperty( "WorldTour", out _ ) ) &&
					(!save.Level.Equals( "jungle", StringComparison.OrdinalIgnoreCase ) || ScienceAngleLibrary() == null) )
					throw new InvalidDataException( "This Jungle save requires Jurassic Tours support." );
			}
			foreach ( var member in save.Staff )
				if ( member.Duty is { } duty ) ParkVisitors.ReadEmployee( duty );
			return save;
		}
		catch ( Exception ex )
		{
			GD.PrintErr( $"[Save] '{path}' could not be read: {ex.Message}" );
			return null;
		}
	}

	internal void EnterFromFiles( string? player, string level, string? path, ParkSnapshot? save, bool campaign = true, bool travel = false )
	{
		if ( !travel )
		{
			SessionProgress = null;
			if ( campaign && GameFolders.TitleOfLevel( level ) == GameTitle.Inc )
			{
				SessionProgress = new ConfigFile();
				if ( save?.Campaign is { } entries )
					foreach ( var entry in entries )
						SessionProgress.SetValue( entry.Section, entry.Key,
							entry.IsBoolean ? Variant.From( entry.Value != 0 ) : Variant.From( entry.Value ) );
				else if ( save?.Version == 1 )
					// Legacy named saves used one local sidecar. Never write back into it.
					SessionProgress.Load( ParkMissions.Store );
			}
		}
		if ( GameFolders.TitleOfLevel( level ) == GameTitle.Inc )
			_advisorClock.Enter( travel, save == null ? 0u : save.FirstHourTime, save == null ? 0L : save.LastStaffHireTicks );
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

		// Restore World land before any path, queue or object gets placed.
		// The saved account already includes these purchases.
		if ( !RestoreLandPurchases( save.LandPurchases ) )
		{
			GD.PrintErr( $"[Save] Invalid land purchase for '{CurrentLevel}'" );
			return;
		}

		// First, so that construction dates are those of the saved day.
		Calendar.Restore( save.Turn );
		RestoreIncWeather( save.IncWeather );
		if ( save.VisitorState != null ) _clockModule.RestoreCheckpoint();
		RestoreAccount( save.Account );
		// Gates.RSE consumes VAR_COMMAND (0/1). Let the original script acknowledge
		// it after the clip. Never manufacture VAR_STATUS or replay terminal 2
		// (Game.exe 0064f640, docs/decompile/park-end.md).
		if ( save.GateOpenRequested is bool open )
			EntranceGate?.SetGateOpen( open );

		var paths = save.Paths.Select( Grid ).ToList();
		_terrainModule.UnlockRestoredTiles( paths.Concat( save.Objects.SelectMany( o => o.Queue ).Select( Grid ) ) );

		var byType = new Dictionary<int, IGameObject>();
		foreach ( var definition in _objectCatalog.GetAll() )
			if ( definition.Metadata is { } info )
				byType.TryAdd( info.Id, definition );
		// 0052a015..0052a023. A World type-2 extra has its own footprint
		// and survives independently of the selected ride. Restore without charging.
		if ( IsWorldPark )
			foreach ( var extra in _worldStandaloneAddons )
				byType.TryAdd( extra.Metadata!.Id, extra );

		int placed = 0, skipped = 0;
		var queued = new List<(Vector2I Anchor, SavedObject Saved, HashSet<Vector2I> Footprint)>();
		// Restore parents first, including the fixed sites. Original Game.exe
		// saves the instance reference (005dd15f..005dd174, 005ddd1a).
		// OpenTP uses the ride's placement anchor, never its template ID.
		foreach ( var saved in save.Objects.OrderBy( o => o.PhotoParent.HasValue ) )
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
			if ( FixedRideId( definition.WadName ) == saved.TypeId && save.VisitorState != null && saved.Queue.Count > 0 &&
				GetNodeOrNull<Node3D>( $"rides/{definition.WadName}" ) is { } site && IsFixedQueueRide( site ) &&
				site.GetNodeOrNull<GodotRideVM>( $"{site.Name}_rse" ) is { IsUnbuiltSpecial: true } vm &&
				FixedQueueInfo( site ) is { } fixedInfo && fixedInfo.Id == saved.TypeId )
			{
				var layout = FixedQueueLayout( site, fixedInfo );
				if ( saved.Entrance is { } door && layout.Footprint.Contains( Grid( door ) ) )
				{
					if ( IsCircuitSite( site ) && !RestoreCircuit( site, fixedInfo, layout.Anchor, saved.Circuit, vm ) )
						throw new System.IO.InvalidDataException( "Incomplete or incompatible circuit in the park save." );
					if ( !IsCircuitSite( site ) ) RegisterFixedQueueRide( site, fixedInfo, layout.Anchor, vm );
					if ( saved.TypeId is 1180 or 3180 ) RestoreTrack( site, fixedInfo.Id, layout.Anchor, saved.Track );
					queued.Add( (layout.Anchor, saved, layout.Footprint) );
					placed++;
				}
				continue;
			}
			// Fixed structures are part of the level and already installed.
			if ( definition.Metadata!.IsSpecial || definition.Metadata.WhichUiType == 4 )
				continue;

			Node3D? parent = null;
			if ( definition.Metadata.IsPhotoBooth )
			{
				if ( saved.PhotoParent is { } tile )
					parent = _terrainModule.RideForBooth( Grid( tile ), definition.Metadata );
				if ( parent == null )
				{
					skipped++;
					GD.Print( $"[Save] '{definition.Id}' has no matching parent ride" );
					continue;
				}
			}
			if ( RestoreObject( definition, saved ) is not { } restored )
			{
				skipped++;
				GD.Print( $"[Save] '{definition.Id}' could not be put back at {saved.TopLeft.X},{saved.TopLeft.Y}" );
				continue;
			}
			if ( parent != null ) LinkPhotoBooth( restored.Anchor, parent );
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

			// A demolished World exit path leaves the door in the ride. Keep
			// its target for the pending handoff (tp.exe 00501570..00501648),
			// without placing a free path. Older saves can have no door at all.
			if ( IsWorldPark && exit == null && saved.Exit is { } lost && footprint.Contains( Grid( lost ) ) &&
				byType[saved.TypeId].Metadata is { HasQueue: true } template )
			{
				var doorInfo = template.Turned( TurnsOfAngle( saved.Angle ) );
				foreach ( var cell in PlacementValidator.GetPlacedShapeCells( doorInfo, anchor.X, anchor.Y ) )
				{
					if ( !cell.IsExit || cell.TileX != lost.X || cell.TileY != lost.Y ) continue;
					var (dx, dy) = cell.DoorStep( doorInfo.PlacementTurns );
					var stub = new Vector2I( cell.TileX + dx, cell.TileY + dy );
					if ( (uint)stub.X < TileGrid.Width && (uint)stub.Y < TileGrid.Height && !footprint.Contains( stub ) )
						exit = stub;
					break;
				}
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

		var work = new Dictionary<ushort, NativeVisitors.StaffSnapshot>();
		int staff = save.Staff.Count( member => RestoreStaff( member, work ) );
		if ( save.VisitorState is { } visitors )
			Visitors?.RestoreCheckpoint( visitors );
		Visitors?.ResumeEmployees( work );
		GD.Print( $"[Save] '{Path.GetFileName( _selectedPath )}': {paths.Count} path tiles, {placed} objects " +
			$"({skipped} skipped), {queued.Count} queues, {staff}/{save.Staff.Count} staff, turn {save.Turn}, cash {Finance?.Balance}" );
	}

	private static readonly TerrainPathConnectionFlags[] PathDirections =
		[TerrainPathConnectionFlags.North, TerrainPathConnectionFlags.East,
		 TerrainPathConnectionFlags.South, TerrainPathConnectionFlags.West];

	private static Vector2I Grid( SavedTile tile ) => new( tile.X, tile.Y );
	private static SavedTile Saved( Vector2I tile ) => new( tile.X, tile.Y );

	private static SavedFinanceHistory CaptureHistory( ParkFinance finance )
	{
		static SavedFinanceMonth Month( OpenTP.Simulation.Finance.IncMonthlyFigures.Month m )
			=> new( m.Income, m.Spending, m.Takings );
		var f = finance.Figures;
		return new( Month( f.Current ), f.Closed is { } past ? Month( past ) : null, f.Partial );
	}

	private void RestoreAccount( SavedAccount saved )
	{
		if ( Finance is not { } finance )
			return;
		if ( !IsWorldPark )
		{
			static OpenTP.Simulation.Finance.IncMonthlyFigures.Month Month( SavedFinanceMonth m )
				=> new( m.Income, m.Spending, m.Takings );
			if ( saved.IncHistory is { Current: { } active } history )
				finance.Figures.Restore( Month( active ), history.Closed is { } past ? Month( past ) : null, history.Partial );
			else
				// Old saves do not contain the month's opening balance or the earlier sales.
				finance.Figures.Restore( default, null, true );
		}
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
		if ( IsWorldPark )
			ParkTerrainRuntime.RestoreWorldDecorationDate( root, metadata, saved.WorldBuiltAtTicks, ParkTimeTicks );
		if ( saved.Circuit != null && IsWorldKart( metadata ) &&
			(saved.Angle != AngleOfTurns( metadata.PlacementTurns ) || !RestoreCircuit( root, metadata, tile, saved.Circuit, null )) )
			throw new InvalidDataException( "Incomplete or incompatible World kart circuit in the park save." );
		if ( saved.TrackAddons != null )
			foreach ( var extra in saved.TrackAddons )
				if ( !RestoreTrackAddon( root, extra ) )
					throw new InvalidDataException( "Invalid World circuit attachment." );
		RestoreTrack( root, metadata.Id, tile, saved.Track, metadata.PlacementTurns );
		return (tile, tiles);
	}

	private bool RestoreStaff( SavedStaff saved, Dictionary<ushort, NativeVisitors.StaffSnapshot> work )
	{
		if ( Staff is not { } staff || !Enum.TryParse<SimulationStaffRole>( saved.Role, out var role ) ||
			(saved.WorldGrade is { } grade && (!IsWorldPark || role is not (SimulationStaffRole.Researcher or SimulationStaffRole.Mechanic) || (uint)grade > 4)) ||
			!_terrainModule.TryGetTerrainTileWorldCenter( saved.Tile.X, saved.Tile.Y, out var centre ) ||
			staff.SpritePath( role, saved.SpriteVariant ) is not { } sprite )
			return false;
		var node = CreateStaffSprite( sprite, centre );
		var member = staff.Restore( role, saved.Name, saved.MonthlyWage, saved.Experience, saved.AgencyTier, saved.SpriteVariant,
			Grid( saved.Tile ), node, saved.WorldGrade, saved.Happiness, saved.Energy );
		if ( !IsWorldPark && (member.Condition != null || role == SimulationStaffRole.Mechanic) && saved.Motivation is { } motivation )
			member.Morale.Restore( motivation );
		if ( saved.Ability != 0 ) staff.Trained( member.EntityId, saved.Ability, saved.Experience );
		if ( saved.PatrolPosition is { } start && saved.PatrolSize is { } size )
			staff.SetPatrol( member.EntityId, new Rect2I( Grid( start ), Grid( size ) ) );
		if ( saved.Duty is { } duty ) work.Add( member.EntityId, ParkVisitors.ReadEmployee( duty ) );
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
			LandPurchases = IsWorldPark && _landPurchases.Count > 0 ? new( _landPurchases ) : null,
			Turn = Calendar.Turn,
			IncWeather = CaptureIncWeather(),
			FirstHourTime = _parkAdvisor == null ? null : _advisorClock.FirstHourTime,
			LastStaffHireTicks = _parkAdvisor == null ? null : _advisorClock.LastStaffHireTicks,
			VisitorState = Visitors?.CaptureCheckpoint(),
			GateOpenRequested = EntranceGate?.GetVar( "VAR_COMMAND" ) switch { 0 => false, 1 => true, _ => null },
			Account = new SavedAccount
			{
				Balance = account.Balance,
				AdmissionFee = account.AdmissionFee,
				LastBalance = account.LastBalance,
				TurnEnteredRed = account.TurnEnteredRed,
				ProfitThisYear = account.ProfitThisYear,
				// A legacy save without a complete month or any new transaction
				// needs no extra record. Its initial account round trips unchanged.
				IncHistory = IsWorldPark || finance.Figures.Partial && finance.Figures.Current == default
					? null : CaptureHistory( finance ),
				Loans = account.Loans.Select( l => new SavedLoan( l.Available, l.Amount, l.AprPercent, l.RepaymentPeriod,
					l.MonthlyRepayment, l.Bought, l.MonthsRepaid, l.LenderNameIndex ) ).ToList(),
			},
		};
		if ( Campaign && SessionProgress is { } progress )
		{
			save.Campaign = new();
			foreach ( string section in progress.GetSections() )
				foreach ( string key in progress.GetSectionKeys( section ) )
				{
					var value = progress.GetValue( section, key );
					bool flag = value.VariantType == Variant.Type.Bool;
					save.Campaign.Add( new( section, key, flag ? (value.AsBool() ? 1 : 0) : value.AsInt32(), flag ) );
				}
		}
		_terrainModule.CaptureSave( save );
		foreach ( var member in Staff?.Members ?? [] )
		{
			var patrol = Staff!.PatrolOf( member.EntityId );
			save.Staff.Add( new SavedStaff
			{
				Role = member.Role.ToString(),
				Name = member.Name,
				MonthlyWage = member.MonthlyWage,
				// Keep absent legacy readings absent, even after another save.
				Happiness = member.Condition?.HappinessPercent,
				Energy = member.Condition?.EnergyPercent,
				Motivation = !IsWorldPark && (member.Condition != null ||
					member.Role == SimulationStaffRole.Mechanic && member.Morale.Value != 100f)
					? member.Morale.Capture() : null,
				Experience = member.Experience,
				AgencyTier = member.AgencyTier,
				WorldGrade = member.WorldGrade,
				SpriteVariant = member.SpriteVariant,
				Tile = Saved( member.Tile ),
				Ability = Staff.AbilityOf( member.EntityId ),
				PatrolPosition = patrol is { } area ? Saved( area.Position ) : null,
				PatrolSize = patrol is { } rect ? Saved( rect.Size ) : null,
				Duty = Visitors?.CaptureEmployee( member.EntityId ),
			} );
		}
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
			save.WriteTo( path );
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
