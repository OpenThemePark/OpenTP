using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// Loads TPI SAM files into typed data objects using the existing
/// OpenTP.SettingsFile / SAMParser infrastructure.
///
/// Usage:
///   var obj  = SamLoader.LoadObject("levels/arabian/rides/carpet/carpet.sam");
///   var lvl  = SamLoader.LoadLevel("levels/science");
///   var miss = SamLoader.LoadMission("missions/miss00.sam");
/// </summary>
public static class SamLoader
{
	// ─────────────────────────────────────────────────────────────────────────
	// Public entry points
	// ─────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// Load a single placeable object SAM (ride, shop, facility, feature,
	/// obstacle, sideshow, or upgrade) from a VFS path.
	/// </summary>
	public static TpiObjectInfo? LoadObject( string vfsPath, string category = "" )
	{
		var rawText = ReadRawText( vfsPath );
		if ( rawText == null ) return null;
		var sf      = ReadObjectSettingsFile( vfsPath, rawText );
		if ( sf == null ) return null;
		var obj     = ParseObject( sf, category );
		if ( obj.IsSpecial ) obj.SpecialSkills = OpenTP.SpecialRideSkills.Read( rawText, sf );
		// SAMParser tokenizes quoted labels at spaces. Keep the complete display name.
		var label = System.Text.RegularExpressions.Regex.Match(rawText,
			@"(?im)^[ \t]*Info\.Name[ \t]+""([^""\r\n]+)""");
		if (label.Success) obj.Name = label.Groups[1].Value;
		obj.Shape    = ParseShapeBlock( rawText, "Info.Shape" );
		obj.Hoarding = ParseShapeBlock( rawText, "Info.Hoarding" );
		if ( obj.Obstacle != null )
			obj.Obstacle.AfterShape = ParseShapeBlock( rawText, "Obstacle.AfterShape" );
		return obj;
	}

	/// <summary>
	/// Load all objects from a level subdirectory (e.g. "levels/arabian/rides").
	/// Each immediate sub-WAD is expected to contain a .sam file with the same
	/// base name as the directory.
	/// </summary>
	public static List<TpiObjectInfo> LoadObjectDirectory( string levelPath,
		string subDir, string category )
	{
		var fs      = OpenTP.Common.GlobalNamespace.FileSystem;
		var result  = new List<TpiObjectInfo>();
		var absDir  = fs.GetAbsolutePath( $"{levelPath}/{subDir}" );

		if ( !Directory.Exists( absDir ) ) return result;

		foreach ( var wadFile in Directory.GetFiles( absDir, "*.wad", OpenTP.GameFolders.AnyCase ) )
		{
			var wadName  = Path.GetFileNameWithoutExtension( wadFile );
			// Scan common SAM filename conventions: same name as dir, or any .sam
			foreach ( var candidate in new[] { wadName, wadName.ToLower(), wadName.ToUpper() } )
			{
				var samPath = $"{levelPath}/{subDir}/{wadName}/{candidate}.sam";
				if ( fs.FileExists( samPath ) )
				{
					var obj = LoadObject( samPath, category );
					if ( obj != null ) result.Add( obj );
					break;
				}
			}
		}
		return result;
	}

	/// <summary>
	/// Load Standard.sam and global.sam for a level folder
	/// (e.g. "levels/science").
	/// </summary>
	public static TpiLevelInfo LoadLevel( string levelVfsPath )
	{
		var info = new TpiLevelInfo();
		var fs   = OpenTP.Common.GlobalNamespace.FileSystem;

		var globalSam   = ReadSettingsFile( $"{levelVfsPath}/global.sam" );
		var standardSam = ReadSettingsFile( $"{levelVfsPath}/Standard.sam" );
		var hoardingsSam = ReadSettingsFile( $"{levelVfsPath}/Hoardings.sam" );

		if ( globalSam != null )   ParseGlobal( globalSam, info );
		if ( standardSam != null ) ParseStandard( standardSam, info );
		if ( hoardingsSam != null ) ParseHoardings( hoardingsSam, info );

		return info;
	}

	/// <summary>
	/// The score settings a category gives its attractions (rides/Rides.sam, sideshow/SideShow.sam),
	/// which each object's own file overrides.
	/// </summary>
	public static (int Value, int DecayDays, int[] NewBonus) LoadScoreDefaults( string level, string category )
	{
		var file = category.ToLowerInvariant() switch { "rides" => "Rides", "sideshow" => "SideShow", _ => null };
		if ( file == null || ReadSettingsFile( $"levels/{level}/{category}/{file}.sam" ) is not { } sf )
			return (0, 0, System.Array.Empty<int>());
		var bonuses = new List<int>();
		for ( int i = 0; Has( sf, $"Attraction[{i}].NewBonus" ); i++ )
			bonuses.Add( Int( sf, $"Attraction[{i}].NewBonus" ) );
		return (Int( sf, "Info.AttractionValue" ), Int( sf, "Info.NewAttractionDecayTime" ), bonuses.ToArray());
	}

	/// <summary>Load a mission file (e.g. "missions/miss00.sam").</summary>
	public static TpiMissionInfo? LoadMission( string vfsPath )
	{
		var sf = ReadSettingsFile( vfsPath );
		if ( sf == null ) return null;
		return ParseMission( sf );
	}

	/// <summary>The moons and planets of a level (SkyObjects[n] in its Standard.sam).</summary>
	public static List<TpiSkyObject> LoadSkyObjects( string level )
	{
		var objects = new List<TpiSkyObject>();
		if ( ReadSettingsFile( $"levels/{level}/Standard.sam" ) is not { } sf )
			return objects;

		for ( int i = 0; sf[$"SkyObjects[{i}].Filename"] is { } file; i++ )
		{
			string key = $"SkyObjects[{i}].";
			if ( file.Trim( '"' ).Length == 0 )
				continue;
			objects.Add( new TpiSkyObject(
				new Godot.Vector3( Float( sf, key + "X" ), Float( sf, key + "Y" ), Float( sf, key + "Z" ) ),
				Float( sf, key + "Size" ), Bool( sf, key + "FrontFlag" ), file.Trim( '"' ) ) );
		}

		return objects;
	}

	/// <summary>
	/// The bank account and construction cost settings of a park: Data/levels/Standard.sam, then
	/// the park's Standard.sam on top (ParkMap_LoadSAM, Game.exe:00648070). The Easy_ variant is
	/// only loaded in game mode 2, which no observed native path selects. Returns null when a
	/// value is missing: no account is better than invented money.
	/// </summary>
	public static OpenTP.Simulation.Finance.ParkEconomyTuning? LoadEconomyTuning( string level )
	{
		var shared = ReadSharedSettings();
		var park = ReadSettingsFile( $"levels/{level}/Standard.sam" );
		if ( shared == null || park == null )
			return null;

		bool complete = true;
		int Value( string key )
		{
			if ( int.TryParse( park[key] ?? shared[key], out int value ) )
				return value;
			Godot.GD.PushWarning( $"[SamLoader] {level}: missing economy setting {key}" );
			complete = false;
			return 0;
		}

		var loans = new OpenTP.Simulation.Finance.LoanOffer[OpenTP.Simulation.Finance.BankAccountCore.LoanCount];
		for ( int i = 0; i < loans.Length; i++ )
			loans[i] = new(
				Value( $"LoanInfo[{i}].LoanAmount" ),
				Value( $"LoanInfo[{i}].APRInPercent" ),
				Value( $"LoanInfo[{i}].RepaymentPeriodInMonths" ),
				Value( $"LoanInfo[{i}].Lendername" ) );

		var tuning = new OpenTP.Simulation.Finance.ParkEconomyTuning(
			Value( "BankAccountInfo.InitialCash" ),
			Value( "BankAccountInfo.InitialAdmissionFee" ),
			loans,
			new OpenTP.Simulation.Finance.ConstructionCosts(
				Value( "Costs.PathCell" ),
				Value( "Costs.QueueCell" ),
				Value( "Costs.MapCell" ),
				Value( "Costs.KartTrackCell" ),
				Value( "Costs.WaterTrackCell" ) ) );
		return complete ? tuning : null;
	}

	// Inc StaffStrike_ConsiderAdvance (00633117) and 00633740..00633fb5.
	public static OpenTP.Simulation.Staff.StaffStrikeRules? LoadStrikeRules( string level )
	{
		var shared = ReadSharedSettings();
		var park = ReadSettingsFile( $"levels/{level}/Standard.sam" );
		if ( shared == null || park == null ) return null;
		int Read( string key ) => int.TryParse( park["Strike." + key] ?? shared["Strike." + key], out int v ) ? v : -1;
		var rules = new OpenTP.Simulation.Staff.StaffStrikeRules( Read( "MinMonthsForStrike" ),
			Read( "MinStaffOfTypeForStrike" ), Read( "EnergyPercentToStrike" ), Read( "HappyPercentToStrike" ),
			Read( "MotivationPercentToStrike" ) );
		return rules.IsValid ? rules : null;
	}

	/// <summary>The hiring settings of the Standard.sam files, or null when a key is missing.</summary>
	public static (OpenTP.Simulation.Staff.StaffCandidateTuning Candidates, OpenTP.Simulation.Staff.StaffPoolTuning Pool)?
		LoadStaffSettings( string level )
	{
		var shared = ReadSharedSettings();
		var park = ReadSettingsFile( $"levels/{level}/Standard.sam" );
		if ( shared == null || park == null )
			return null;

		bool complete = true;
		int Value( string key )
		{
			if ( int.TryParse( park[key] ?? shared[key], out int value ) )
				return value;
			Godot.GD.PushWarning( $"[SamLoader] {level}: missing staff setting {key}" );
			complete = false;
			return 0;
		}

		bool world = OpenTP.GameFolders.TitleOfLevel( level ) == OpenTP.GameTitle.World;
		var roles = System.Enum.GetValues<OpenTP.Simulation.Staff.SimulationStaffRole>();
		string Plural( OpenTP.Simulation.Staff.SimulationStaffRole role )
			=> role == OpenTP.Simulation.Staff.SimulationStaffRole.Handyman ? "Handymen" : role + "s";
		// Gardeners have no key of their own for these; the pool reads the handyman figures.
		System.Collections.Generic.Dictionary<OpenTP.Simulation.Staff.SimulationStaffRole, int> PerRole( string prefix, string suffix, bool gardeners )
		{
			var values = new System.Collections.Generic.Dictionary<OpenTP.Simulation.Staff.SimulationStaffRole, int>();
			foreach ( var role in roles )
				values[role] = (world || !gardeners) && role == OpenTP.Simulation.Staff.SimulationStaffRole.Gardener
					? 0 : Value( $"StaffPoolInfo.{prefix}{Plural( role )}{suffix}" );
			return values;
		}

		var pool = new OpenTP.Simulation.Staff.StaffPoolTuning(
			PerRole( "BeginningNumberOf", "", gardeners: false ),
			PerRole( "Max", "", gardeners: true ),
			PerRole( "Min", "InPool", gardeners: true ),
			PerRole( "Max", "InPark", gardeners: true ),
			Value( "StaffPoolInfo.TimeBetweenStaffUpdates" ),
			Value( "StaffPoolInfo.MaxNumberOfStaffPerUpdate" ) );
		if ( world )
		{
			// The World researcher has five pay grades. Missing optional settings
			// must not suppress the rest of the hiring pool in an older custom park.
			int Number( string key ) => int.TryParse( park[key] ?? shared[key], out int n ) ? n : -1;
			int[] Five( string kind, string field ) => System.Array.ConvertAll(
				new[] { 0, 1, 2, 3, 4 }, i => Number( $"{kind}[{i}].{field}" ) );
			var wages = Five( "PerGradeStaffConsts", "BaseWage" );
			OpenTP.Simulation.Staff.WorldMechanicSettings? MechanicSettings()
			{
				var duration = Five( "MechanicConstsPerGrade", "WorkDuration" );
				int avg = Number( "StaffPoolInfo.AvgGradeOfMechanics" );
				int pay = Number( "PerTypeStaffConsts[1].PayMultiplier" );
				if ( avg is < 0 or > 4 || pay < 0 || Array.Exists( wages, n => n < 0 ) ||
					Array.Exists( duration, n => n < 0 ) ) return null;
				return new( avg, pay, wages, duration );
			}
			OpenTP.Simulation.Research.WorldResearchSettings? ResearchSettings()
			{
				var abilities = Five( "ResearcherConstsPerGrade", "ResearchAbility" );
				var effort = Five( "ResearchCategories", "Effort" );
				var tech = Five( "ResearchTech", "PercentageForThisTech" );
				int avg = Number( "StaffPoolInfo.AvgGradeOfResearchers" );
				int pay = Number( "PerTypeStaffConsts[4].PayMultiplier" );
				int load = Number( "Research.StartingWorkLoad" );
				if ( avg is < 0 or > 4 || pay < 0 || load is < 0 or > 100 || Array.Exists( wages, n => n < 0 ) ||
					Array.Exists( abilities, n => n < 0 ) || Array.Exists( effort, n => n < 0 ) ||
					Array.Exists( tech, n => n < 0 ) ) return null;
				return new( avg, pay, wages, abilities, load, effort, tech );
			}
			var compatibility = OpenTP.Simulation.Staff.StaffCandidateTuning.OriginalStandard with
			{
				StaffTimeoutTime = Value( "StaffPoolInfo.StaffTimeoutTime" ),
				Motivation = null,
				WorldResearch = ResearchSettings(),
				WorldMechanics = MechanicSettings(),
			};
			return complete ? (compatibility, pool) : null;
		}

		var experience = PerRole( "AvgExperienceOf", "", gardeners: false );
		// Staff_InitSlot type 5 reads the handyman average-experience global.
		experience[OpenTP.Simulation.Staff.SimulationStaffRole.Gardener] = experience[OpenTP.Simulation.Staff.SimulationStaffRole.Handyman];

		var maximumWage = new System.Collections.Generic.Dictionary<OpenTP.Simulation.Staff.SimulationStaffRole, int>();
		foreach ( var role in roles )
			maximumWage[role] = Value( $"{role}.MaxWage" );

		var agencies = new System.Collections.Generic.List<OpenTP.Simulation.Staff.StaffAgencyTier>();
		for ( int i = 0; i < 4; i++ )
			agencies.Add( new OpenTP.Simulation.Staff.StaffAgencyTier(
				Value( $"StaffAgencies[{i}].RequiredPromotionLevel" ),
				Value( $"StaffAgencies[{i}].InitialWageModifier" ),
				Value( $"StaffAgencies[{i}].InitialExperienceModifier" ),
				Value( $"StaffAgencies[{i}].MotivationGainModifier" ),
				Value( $"StaffAgencies[{i}].MotivationLossModifier" ),
				Value( $"StaffAgencies[{i}].HappinessRecuperationModifier" ),
				Value( $"StaffAgencies[{i}].RecuperationModifier" ) ) );

		float Rate( string key )
		{
			if ( float.TryParse( park[key] ?? shared[key], System.Globalization.NumberStyles.Float,
				System.Globalization.CultureInfo.InvariantCulture, out var value ) ) return value;
			Godot.GD.PushWarning( $"[SamLoader] {level}: missing staff setting {key}" );
			complete = false;
			return 0;
		}

		var candidates = new OpenTP.Simulation.Staff.StaffCandidateTuning(
			experience,
			maximumWage,
			ExperienceVariation: Value( "StaffPoolInfo.AvgWageDifference" ),
			MaximumExperience: Value( "AllStaffConstants.MaxExperience" ),
			StaffTimeoutTime: Value( "StaffPoolInfo.StaffTimeoutTime" ),
			Agencies: agencies,
			Motivation: new( Value( "AllStaffConstants.UnHappyWageVal" ), Value( "AllStaffConstants.HappyWageVal" ),
				Rate( "AllStaffConstants.MinHappinessRecuperationRate" ), Rate( "AllStaffConstants.MaxHappinessRecuperationRate" ),
				Rate( "AllStaffConstants.MinRecuperationRate" ), Rate( "AllStaffConstants.MaxRecuperationRate" ) )
			{
				Rest = new( Value( "AllStaffConstants.RestLevel" ), Value( "AllStaffConstants.HappyHitCosNoRestArea" ),
					Value( "AllStaffConstants.HappyHitCosRoomInaccessible" ), Value( "AllStaffConstants.StaffSlackingEnergy" ),
					Value( "AllStaffConstants.MinDistanceForSlacking" ), Value( "AllStaffConstants.StaffRoomCapacity" ) )
			} );
		return complete ? (candidates, pool) : null;
	}

	/// <summary>
	/// The visitor, arrival and fixed item settings of a park: levels/Standard.sam with the
	/// park's Standard.sam on top. Null when a value is missing.
	/// </summary>
	public static (OpenTP.Simulation.Visitors.VisitorSettings Visitors, OpenTP.Simulation.Visitors.ArrivalSettings Arrival,
		OpenTP.Simulation.Visitors.VisitorLayout Layout)? LoadVisitorSettings( string level )
	{
		var shared = ReadSharedSettings();
		var park = ReadSettingsFile( $"levels/{level}/Standard.sam" );
		if ( shared == null || park == null )
			return null;

		bool complete = true;
		string Text( string key )
		{
			if ( (park[key] ?? shared[key]) is { } value )
				return value;
			Godot.GD.PushWarning( $"[SamLoader] {level}: missing visitor setting {key}" );
			complete = false;
			return "0";
		}
		int Value( string key ) => int.TryParse( Text( key ), out int value ) ? value : 0;
		float Real( string key ) => float.TryParse( Text( key ), System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out float value ) ? value : 0;
		OpenTP.Simulation.World.NativeCell Cell( string prefix )
			=> new( (byte)Value( $"{prefix}PosX" ), (byte)Value( $"{prefix}PosY" ) );

		// World has one set of eight children, no Generation column and two named booths.
		// Keep the full Inc layout when it is the mounted game.
		bool world = OpenTP.GameFolders.TitleOfLevel( level ) == OpenTP.GameTitle.World;
		string row = world ? "].PreferredExcitement.StartingCash.BoredomThreshold"
			: "].PreferredExcitement.StartingCash.BoredomThreshold.Generation";
		// PeepTypes rows carry four values on one line, which SettingsFile does not keep.
		var types = new System.Collections.Generic.SortedDictionary<int, OpenTP.Simulation.Visitors.VisitorType>();
		foreach ( var text in new[] { world ? null : ReadIncSharedText(), ReadRawText( "levels/Standard.sam" ), ReadRawText( $"levels/{level}/Standard.sam" ) } )
		foreach ( var line in (text ?? string.Empty).Split( '\n' ) )
		{
			var fields = line.Split( (char[]?)null, System.StringSplitOptions.RemoveEmptyEntries );
			if ( fields.Length >= 4 && fields[0].StartsWith( "PeepTypes[", System.StringComparison.Ordinal ) &&
				 fields[0].EndsWith( row, System.StringComparison.Ordinal ) &&
				 int.TryParse( fields[0].AsSpan( 10, fields[0].IndexOf( ']' ) - 10 ), out int index ) &&
				 int.TryParse( fields[1], out int excitement ) && int.TryParse( fields[2], out int cash ) &&
				 int.TryParse( fields[3], out int boredom ) )
				types[index] = new( excitement, cash, boredom );
		}

		int expected = world ? 8 : 24;
		if ( types.Count != expected || !types.ContainsKey( 0 ) || !types.ContainsKey( expected - 1 ) )
			return null;

		// World's Standard.sam describes the three tolerances next to PerfectRide,
		// GoodRide and OKRide. Inc publishes separate match settings.
		var visitors = new OpenTP.Simulation.Visitors.VisitorSettings(
			Value( "PeepInfo.ExitLevel" ), Value( "PeepInfo.ExitLevelVar" ), Value( "PeepInfo.StartingCashVarPc" ),
			Value( "PeepInfo.PrankeryLikelihood" ), Value( "PeepInfo.ExcitementToCostDivisor" ),
			Value( "PeepInfo.MinimumEntryFee" ), Real( "PeepInfo.CheapPriceMultiplier" ),
			Real( "PeepInfo.AveragePriceMultiplier" ), Real( "PeepInfo.ExpensivePriceMultiplier" ),
			Value( "PeepInfo.SmallHappinessChange" ), Value( "PeepInfo.MediumHappinessChange" ),
			Value( "PeepInfo.BigHappinessChange" ), world ? 100 : Value( "PeepInfo.PercentageOfKids" ),
			world ? 0 : Value( "PeepInfo.PercentageOfParents" ), world ? 0 : Value( "PeepInfo.PercentageOfGrandparents" ),
			System.Linq.Enumerable.ToArray( types.Values ),
			new OpenTP.Simulation.Visitors.RideChoiceSettings(
				new( (ushort)Value( "PeepInfo.DecisionVarDistWeight" ), (ushort)Value( "PeepInfo.DecisionVarQueueWeight" ),
					(ushort)Value( "PeepInfo.DecisionVarExcitementWeight" ), (ushort)Value( "PeepInfo.DecisionVarThirstWeight" ),
					(ushort)Value( "PeepInfo.DecisionVarHungerWeight" ), (ushort)Value( "PeepInfo.DecisionVarToiletWeight" ),
					(ushort)Value( "PeepInfo.DecisionVarIllnessWeight" ) ),
				Value( "PeepInfo.DecisionVariable1" ), Value( "PeepInfo.DecisionVariable2" ),
				world ? 5 : Value( "PeepInfo.PerfectExcitementMatch" ), world ? 15 : Value( "PeepInfo.GoodExcitementMatch" ),
				world ? 40 : Value( "PeepInfo.OKExcitementMatch" ), Value( "PeepInfo.PerfectRide" ),
				Value( "PeepInfo.GoodRide" ), Value( "PeepInfo.OKRide" ) ) );
		if ( !world )
			visitors = visitors with
			{
				Pranks = new( Value( "PeepInfo.PrankHappinessThreshold" ), Value( "PeepInfo.PrankLikelihood" ),
					Value( "PeepInfo.StinkbombLikelihood" ), Value( "Guard.MinWorkDuration" ), Value( "Guard.MaxWorkDuration" ),
					Value( "AllStaffConstants.MotivationFactor" ), Value( "AllStaffConstants.RestLevel" ),
					Cell( "KidRelease[0]." ), Cell( "KidRelease[1]." ) )
				{
					WhingeDuration = Value( "PeepInfo.WhingeDuration" ), RumoursArea = Value( "PeepInfo.ViciousRumoursArea" ),
					WhingeArea = Value( "PeepInfo.WhingeToStaffArea" ), BinFireRisk = Value( "LitterBin.FireRisk" ),
				},
				DistanceWeightForPhoto = Value( "PeepInfo.DistanceWeightForPhoto" ),
				SatisfactionWeightForPhoto = Value( "PeepInfo.SatisfactionWeightForPhoto" ),
				PhotoThreshold = Value( "PeepInfo.PhotoThreshold" )
			};
		// What brings a thought bubble up; the shipped values stand where a file has none.
		var thoughts = new OpenTP.Simulation.Visitors.ThoughtSettings();
		float Threshold( string name, float shipped ) => float.TryParse( park[$"PeepInfo.ThoughtBubble{name}"]
				?? shared[$"PeepInfo.ThoughtBubble{name}"], System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out float value ) ? value : shipped;
		visitors = visitors with { Thoughts = new(
			(int)Threshold( "Hungry", thoughts.Hungry ), (int)Threshold( "Thirsty", thoughts.Thirsty ),
			(int)Threshold( "NeedTheLoo", thoughts.NeedTheLoo ), (int)Threshold( "Sick", thoughts.Sick ),
			Threshold( "Mess", thoughts.Mess ), (int)Threshold( "Happy", thoughts.Happy ),
			(int)Threshold( "Unhappy", thoughts.Unhappy ) ) };
		var arrival = new OpenTP.Simulation.Visitors.ArrivalSettings(
			Value( "Arrival.MinPeople" ), Value( "Arrival.TimeBetweenArrivals" ),
			Value( "Arrival.NewParkBonus" ), Value( "Arrival.PointsPerVisitor" ) );

		var booths = new OpenTP.Simulation.World.NativeCell[world ? 2 : Value( "FixedItemInfo.NumTicketBooths" )];
		for ( int i = 0; i < booths.Length; i++ )
			booths[i] = Cell( world ? $"FixedItemInfo.TicketBooth{(char)('A' + i)}" : $"TicketBooth[{i}]." );
		var layout = new OpenTP.Simulation.Visitors.VisitorLayout( booths,
			new[] { Cell( "FixedItemInfo.EntranceA" ), Cell( "FixedItemInfo.EntranceB" ) },
			// Only the larger vehicles stop at B and C, and not every park has a third stop.
			park["FixedItemInfo.BusStopCPosX"] == null && shared["FixedItemInfo.BusStopCPosX"] == null
				? new[] { Cell( "FixedItemInfo.BusStopA" ), Cell( "FixedItemInfo.BusStopB" ) }
				: new[] { Cell( "FixedItemInfo.BusStopA" ), Cell( "FixedItemInfo.BusStopB" ), Cell( "FixedItemInfo.BusStopC" ) } );
		return complete && booths.Length > 0 ? (visitors, arrival, layout) : null;
	}

	// ─────────────────────────────────────────────────────────────────────────
	// SAM → TpiObjectInfo
	// ─────────────────────────────────────────────────────────────────────────

	private static TpiObjectInfo ParseObject( OpenTP.SettingsFile sf, string category )
	{
		var obj = new TpiObjectInfo { Category = category };

		obj.Id       = Int( sf, "Info.Id" );
		obj.Name     = Str( sf, "Info.Name" ).Trim( '"' );
		obj.IsChoosable        = Bool( sf, "Info.IsChoosable" );
		obj.HasQueue           = Bool( sf, "Info.HasQueue" );
		obj.IsObstacle         = Bool( sf, "Info.IsObstacle" );
		obj.IsOutsideFeature   = Bool( sf, "Info.IsOutsideFeature" );
		obj.IsSpecial          = Bool( sf, "Info.IsSpecial" );
		obj.BreakBelow         = (int)Float( sf, "RideBreakDown.WarnPlayer" );
		if ( float.TryParse( sf["RideBreakDown.Imminent"], System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out float imminent ) )
			obj.BreakdownImminent = imminent;
		obj.IsPhotoBooth       = Bool( sf, "Info.IsPhotoBooth" );
		obj.IsUsable           = Bool( sf, "Info.IsUsable" );
		obj.IsFoodAndDrinkShop = Bool( sf, "Info.IsFoodAndDrinkShop" );
		obj.DontApplyOffset    = Bool( sf, "Info.DontApplyOffset" );
		obj.GotoExitMode       = Bool( sf, "Info.GotoExitMode" );
		obj.RunsContinuously   = Bool( sf, "Info.RunsContinuously" );
		obj.WhichUiType        = Int( sf, "Info.WhichUIType" );
		obj.IsCameraPath       = Bool( sf, "Info.IsCameraPath" );
		obj.GateTo             = Int( sf, "Info.GateTo" );
		obj.GenderSpecific     = Int( sf, "Info.GenderSpecific" );
		obj.RideTypeStringIndex = Int( sf, "Info.RideTypeStringIndex" );
		obj.DurationUnit       = Int( sf, "Info.DurationUnit" );
		var previewAnimType    = Str( sf, "Info.PreviewAnimType" );
		obj.PreviewAnimType    = TpiObjectInfo.NormalizeSamString( previewAnimType, "m" );
		obj.PreviewAnimNum     = Int( sf, "Info.PreviewAnimNum" );
		obj.OverwritePriority  = Int( sf, "Info.OverwritePriority" );
		obj.MapOffsetX         = Int( sf, "Info.MapOffsetX" );
		obj.MapOffsetY         = Int( sf, "Info.MapOffsetY" );
		obj.HasEngineMapOffsetOverride = int.TryParse( sf["Info.EngineMapOffsetOverrideX"], out _ )
			|| int.TryParse( sf["Info.EngineMapOffsetOverrideY"], out _ );
		obj.EngineMapOffsetX   = Int( sf, "Info.EngineMapOffsetOverrideX" );
		obj.EngineMapOffsetY   = Int( sf, "Info.EngineMapOffsetOverrideY" );
		obj.FootprintWidth     = Int( sf, "Info.EngineFootprintWidthOverride" );
		obj.FootprintHeight    = Int( sf, "Info.EngineFootprintHeightOverride" );
		obj.CreateParticleEffect  = Int( sf, "Info.CreateParticleEffect" );
		obj.DestroyParticleEffect = Int( sf, "Info.DestroyParticleEffect" );
		obj.ExpectedPrice   = Int( sf, "Info.ExpectedPrice" );
		obj.AttractionValue = Int( sf, "Info.AttractionValue" );
		obj.HasAttractionValue = Has( sf, "Info.AttractionValue" );
		obj.NewAttractionDecayTime = Has( sf, "Info.NewAttractionDecayTime" ) ? Int( sf, "Info.NewAttractionDecayTime" ) : null;
		obj.WorkingLife     = Int( sf, "Info.WorkingLife" );

		obj.ResearchGroup    = Int( sf, "Research.Group" );
		obj.ResearchType     = Int( sf, "Research.Type" );
		obj.ResearchCategory = Int( sf, "Research.Category" );
		obj.ResearchLinkedWith = Int( sf, "Research.LinkedWith" );

		obj.KidScorePct         = IntDef( sf, "GenerationModifier.KidScorePercentage", 100 );
		obj.ParentScorePct      = IntDef( sf, "GenerationModifier.ParentScorePercentage", 100 );
		obj.GrandparentScorePct = IntDef( sf, "GenerationModifier.GrandparentScorePercentage", 100 );

		obj.Weather = ParseWeather( sf );
		obj.Usage   = ParseUsage( sf );
		obj.Upgrades = ParseUpgrades( sf );

		var bonuses = new List<int>();
		for ( int i = 0; ; i++ )
		{
			var key = $"Attraction[{i}].NewBonus";
			if ( !Has( sf,key ) ) break;
			bonuses.Add( Int( sf, key ) );
		}
		obj.AttractionBonus = bonuses.ToArray();

		if ( Bool( sf, "Bumper.WhichTrackType" ) || Has( sf,"Bumper.WhichTrackType" ) )
			obj.Bumper = ParseBumper( sf );

		var meshes = new List<string>();
		for ( int i = 0; ; i++ )
		{
			var key = $"SupplementalMeshes[{i}].FileName";
			if ( !Has( sf,key ) ) break;
			meshes.Add( Str( sf, key ).Trim( '"' ) );
		}
		obj.SupplementalMeshes = meshes.ToArray();

		var staff = new List<TpiStaffRequirement>();
		for ( int i = 0; ; i++ )
		{
			var typeKey = $"RStaff[{i}].SType";
			if ( !Has( sf,typeKey ) ) break;
			staff.Add( new TpiStaffRequirement
			{
				StaffType = Int( sf, typeKey ),
				Ability   = Int( sf, $"RStaff[{i}].SA" )
			} );
		}
		obj.RequiredStaff = staff.ToArray();


		if ( obj.IsObstacle )
			obj.Obstacle = ParseObstacle( sf );

		if ( Has( sf,"AddOn.UpgradesId" ) || Has( sf,"AddOn.UpgradeType" ) )
			obj.Addon = ParseAddon( sf );

		return obj;
	}

	private static TpiWeatherModifier ParseWeather( OpenTP.SettingsFile sf ) => new()
	{
		RainPercentage     = IntDef( sf, "WeatherModifier.RainPercentage",     100 ),
		SnowPercentage     = IntDef( sf, "WeatherModifier.SnowPercentage",     100 ),
		StormPercentage    = IntDef( sf, "WeatherModifier.StormPercentage",    100 ),
		HeatWavePercentage = IntDef( sf, "WeatherModifier.HeatWavePercentage", 100 ),
		ClosedDuringRain   = Bool( sf, "WeatherModifier.ClosedDuringRain" ),
		ClosedDuringSnow   = Bool( sf, "WeatherModifier.ClosedDuringSnow" ),
	};

	private static TpiUsageInfo ParseUsage( OpenTP.SettingsFile sf ) => new()
	{
		InitPricePerUse   = Int( sf, "UsageInfo.InitPricePerUse" ),
		InitCostOfGoods   = Int( sf, "UsageInfo.InitCostOfGoods" ),
		MinCapacity       = Int( sf, "UsageInfo.MinCapacity" ),
		MaxCapacity       = Int( sf, "UsageInfo.MaxCapacity" ),
		MinDuration       = Int( sf, "UsageInfo.MinDuration" ),
		MaxDuration       = Int( sf, "UsageInfo.MaxDuration" ),
		MaxSpeed          = Int( sf, "UsageInfo.MaxSpeed" ),
		ExcitementLevel   = Int( sf, "UsageInfo.ExcitementLevel" ),
		NumSimultAnims    = IntDef( sf, "UsageInfo.NumSimultAnims", 1 ),
		GoldenTicketCost  = Int( sf, "UsageInfo.GoldenTicketCost" ),
		EntryCellX = Float( sf, "UsageInfo.EntryCellStandPosX" ),
		EntryCellY = Float( sf, "UsageInfo.EntryCellStandPosY" ),
		ExitCellX  = Float( sf, "UsageInfo.ExitCellAppearPosX" ),
		ExitCellY  = Float( sf, "UsageInfo.ExitCellAppearPosY" ),
		RideHandlesSprite = Bool( sf, "UsageInfo.RideHandlesSprite" ),
		RequiresTeleport  = Bool( sf, "UsageInfo.RequiresTeleport" ),
		IsIndoors         = Bool( sf, "UsageInfo.ISIndoors" ),
		ConstrainCamera   = Bool( sf, "UsageInfo.ConstrainCamera" ),
		RequiresWatering  = Bool( sf, "UsageInfo.RequiresWatering" ),
		SingleInstance    = Bool( sf, "UsageInfo.SingleInstance" ),
		ThinkingSpace     = Bool( sf, "UsageInfo.ThinkingSpace" ),
		ChillsYouOut      = Bool( sf, "UsageInfo.ChillsYouOut" ),
		ProvidesRelief    = Bool( sf, "UsageInfo.ProvidesRelief" ),
		HoldsLitter       = Bool( sf, "UsageInfo.HoldsLitter" ),
		ProvidesSecurity  = Bool( sf, "UsageInfo.ProvidesSecurity" ),
		IsInfoDesk        = Bool( sf, "UsageInfo.IsInfoDesk" ),
		ShopType          = Int( sf, "UsageInfo.ShopType" ),
		ThirstEffect      = Int( sf, "UsageInfo.ThirstEffect" ),
		HungerEffect      = Int( sf, "UsageInfo.HungerEffect" ),
		VomitEffect       = Int( sf, "UsageInfo.VomitEffect" ),
		HappinessEffect   = Int( sf, "UsageInfo.HappinessEffect" ),
		LitterEffect      = Int( sf, "UsageInfo.LitterEffect" ),
		ToiletEffect      = Int( sf, "UsageInfo.ToiletEffect" ),
		AppearanceEffect  = Int( sf, "UsageInfo.AppearanceEffect" ),
		SpecialIngredient = Int( sf, "UsageInfo.SpecialIngredient" ),
		InitChanceOfLosing = Int( sf, "UsageInfo.InitChanceOfLoosing" ),
		RipOffOK          = Int( sf, "UsageInfo.RipOffOK" ),
	};

	private static TpiUpgradeLevel[] ParseUpgrades( OpenTP.SettingsFile sf )
	{
		var levels = new List<TpiUpgradeLevel>();
		for ( int i = 0; ; i++ )
		{
			// At least one of these must be present for the upgrade level to exist
			if ( !Has( sf,$"Upgrades[{i}].CostOfUpgrade" ) &&
			     !Has( sf,$"Upgrades[{i}].InitCapacity" ) ) break;

			levels.Add( new TpiUpgradeLevel
			{
				CostOfUpgrade         = Int( sf, $"Upgrades[{i}].CostOfUpgrade" ),
				DurationOfUpgrade     = Int( sf, $"Upgrades[{i}].DurationOfUpgrade" ),
				CostOfResearch        = Int( sf, $"Upgrades[{i}].CostOfResearch" ),
				InitCapacity          = Int( sf, $"Upgrades[{i}].InitCapacity" ),
				RedLineCapacity       = Int( sf, $"Upgrades[{i}].RedLineCapacity" ),
				QueueWaitTimeConstant = Int( sf, $"Upgrades[{i}].QueueWaitTimeConstant" ),
				WearRate              = Int( sf, $"Upgrades[{i}].WearRate" ),
				RedLineSpeed          = Int( sf, $"Upgrades[{i}].RedLineSpeed" ),
				RunningCost           = Int( sf, $"Upgrades[{i}].RunningCost" ),
				InitDuration          = Int( sf, $"Upgrades[{i}].InitDuration" ),
				InitSpeed             = Int( sf, $"Upgrades[{i}].InitSpeed" ),
				RedLineDuration       = Int( sf, $"Upgrades[{i}].RedLineDuration" ),
				ScrapValueByYear      = new[]
				{
					Int( sf, $"Upgrades[{i}].ScrapValueYear1" ), Int( sf, $"Upgrades[{i}].ScrapValueYear2" ),
					Int( sf, $"Upgrades[{i}].ScrapValueYear3" ), Int( sf, $"Upgrades[{i}].ScrapValueYear4" ),
				},
			} );
		}
		return levels.ToArray();
	}

	private static TpiBumperInfo ParseBumper( OpenTP.SettingsFile sf ) => new()
	{
		WhichTrackType = Int( sf, "Bumper.WhichTrackType" ),
		BumperType     = Int( sf, "Bumper.BumperType" ),
		NorthXAdjust   = Int( sf, "Bumper.NorthXAdjust" ),
		NorthYAdjust   = Int( sf, "Bumper.NorthYAdjust" ),
		EastXAdjust    = Int( sf, "Bumper.EastXAdjust" ),
		EastYAdjust    = Int( sf, "Bumper.EastYAdjust" ),
		SouthXAdjust   = Int( sf, "Bumper.SouthXAdjust" ),
		SouthYAdjust   = Int( sf, "Bumper.SouthYAdjust" ),
		WestXAdjust    = Int( sf, "Bumper.WestXAdjust" ),
		WestYAdjust    = Int( sf, "Bumper.WestYAdjust" ),
	};

	private static TpiObstacleData ParseObstacle( OpenTP.SettingsFile sf ) => new()
	{
		ShapeOffsetX   = Int( sf, "Obstacle.ShapeOffsetX" ),
		ShapeOffsetY   = Int( sf, "Obstacle.ShapeOffsetY" ),
		ReplaceWithId  = Int( sf, "Obstacle.ReplaceWithID" ),
		EntranceX      = Int( sf, "Obstacle.EntranceX" ),
		EntranceY      = Int( sf, "Obstacle.EntranceY" ),
		DeleteAfterUse = Bool( sf, "Obstacle.DeleteAfterUse" ),
	};

	private static TpiAddonInfo ParseAddon( OpenTP.SettingsFile sf ) => new()
	{
		UpgradesId      = Int( sf, "AddOn.UpgradesId" ),
		UpgradesAnyRide = Bool( sf, "AddOn.UpgradesAnyRide" ),
		UpgradeType     = Int( sf, "AddOn.UpgradeType" ),
		UpgradeDistance = Int( sf, "AddOn.UpgradeDistance" ),
	};

	// ─────────────────────────────────────────────────────────────────────────
	// SAM → TpiLevelInfo
	// ─────────────────────────────────────────────────────────────────────────

	private static void ParseGlobal( OpenTP.SettingsFile sf, TpiLevelInfo info )
	{
		info.CanEarnTickets    = Bool( sf, "Tickets.CanEarnTicketsInTheme" );
		info.CanSpendTickets   = Bool( sf, "Tickets.CanSpendTicketsInTheme" );
		info.AvailableFromStart = Bool( sf, "ParkInfo.AvailableFromStart" );
		info.GateObjectId      = Int( sf, "ParkName.GateObjectId" );
	}

	private static void ParseStandard( OpenTP.SettingsFile sf, TpiLevelInfo info )
	{
		info.HeightfieldXStart = Int( sf, "MapInfo.HeightfieldXStart" );
		info.HeightfieldYStart = Int( sf, "MapInfo.HeightfieldYStart" );
		info.HeightfieldWidth  = Int( sf, "MapInfo.HeightfieldWidth" );
		info.HeightfieldHeight = Int( sf, "MapInfo.HeightfieldHeight" );
		info.FixedItemOriginX  = Int( sf, "MapInfo.FixedItemOriginX" );
		info.FixedItemOriginY  = Int( sf, "MapInfo.FixedItemOriginY" );

		info.AvgGradeHandymen     = IntDef( sf, "StaffPoolInfo.AvgGradeOfHandymen",     2 );
		info.AvgGradeMechanics    = IntDef( sf, "StaffPoolInfo.AvgGradeOfMechanics",    2 );
		info.AvgGradeEntertainers = IntDef( sf, "StaffPoolInfo.AvgGradeOfEntertainers", 2 );
		info.AvgGradeGuards       = IntDef( sf, "StaffPoolInfo.AvgGradeOfGuards",       2 );
		info.AvgGradeResearchers  = IntDef( sf, "StaffPoolInfo.AvgGradeOfResearchers",  2 );

		var fi = new TpiFixedItemLayout
		{
			BusStopAX = Int( sf, "FixedItemInfo.BusStopAPosX" ),
			BusStopAY = Int( sf, "FixedItemInfo.BusStopAPosY" ),
			BusStopBX = Int( sf, "FixedItemInfo.BusStopBPosX" ),
			BusStopBY = Int( sf, "FixedItemInfo.BusStopBPosY" ),
			BusStopCX = Int( sf, "FixedItemInfo.BusStopCPosX" ),
			BusStopCY = Int( sf, "FixedItemInfo.BusStopCPosY" ),
			CrossingBSSideAX  = Int( sf, "FixedItemInfo.CrossingBSSideAPosX" ),
			CrossingBSSideAY  = Int( sf, "FixedItemInfo.CrossingBSSideAPosY" ),
			CrossingBSSideBX  = Int( sf, "FixedItemInfo.CrossingBSSideBPosX" ),
			CrossingBSSideBY  = Int( sf, "FixedItemInfo.CrossingBSSideBPosY" ),
			CrossingParkSideAX = Int( sf, "FixedItemInfo.CrossingParkSideAPosX" ),
			CrossingParkSideAY = Int( sf, "FixedItemInfo.CrossingParkSideAPosY" ),
			CrossingParkSideBX = Int( sf, "FixedItemInfo.CrossingParkSideBPosX" ),
			CrossingParkSideBY = Int( sf, "FixedItemInfo.CrossingParkSideBPosY" ),
			EntranceAX = Int( sf, "FixedItemInfo.EntranceAPosX" ),
			EntranceAY = Int( sf, "FixedItemInfo.EntranceAPosY" ),
			EntranceBX = Int( sf, "FixedItemInfo.EntranceBPosX" ),
			EntranceBY = Int( sf, "FixedItemInfo.EntranceBPosY" ),
			StrikeAreaStartX = Int( sf, "FixedItemInfo.StrikeAreaStartX" ),
			StrikeAreaStartY = Int( sf, "FixedItemInfo.StrikeAreaStartY" ),
			StrikeAreaSizeX  = Int( sf, "FixedItemInfo.StrikeAreaSizeX" ),
			StrikeAreaSizeY  = Int( sf, "FixedItemInfo.StrikeAreaSizeY" ),
		};
		info.FixedItems = fi;

		int numBooths = Int( sf, "FixedItemInfo.NumTicketBooths" );
		var booths = new List<TpiTicketBooth>();
		for ( int i = 0; i < numBooths; i++ )
		{
			if ( !Has( sf,$"TicketBooth[{i}].PosX" ) ) break;
			booths.Add( new TpiTicketBooth
			{
				PosX  = Int( sf, $"TicketBooth[{i}].PosX" ),
				PosY  = Int( sf, $"TicketBooth[{i}].PosY" ),
				Angle = Int( sf, $"TicketBooth[{i}].Angle" ),
			} );
		}
		info.TicketBooths = booths.ToArray();

		var seasons = new TpiSeasonWeather[4];
		for ( int i = 0; i < 4; i++ )
		{
			seasons[i] = new TpiSeasonWeather
			{
				HeatwavePct = Int( sf, $"Seasons[{i}].PercentageChanceForHeatwave" ),
				RainPct     = Int( sf, $"Seasons[{i}].PercentageChanceForRain" ),
				StormPct    = Int( sf, $"Seasons[{i}].PercentageChanceForStorm" ),
				SnowPct     = Int( sf, $"Seasons[{i}].PercentageChanceForSnow" ),
			};
		}
		info.Seasons = seasons;

		info.FogColour                  = Int( sf, "ThemeEngine.FogColour" );
		info.AmbientLightLevel          = UInt( sf, "ThemeEngine.AmbientLightLevel" );
		info.DirectionalLightLevel      = UInt( sf, "ThemeEngine.DirectionalLightLevel" );
		info.ProceduralTexturingXOffset = Int( sf, "ThemeEngine.ProceduralTexturingXOffset" );
		info.ProceduralTexturingYOffset = Int( sf, "ThemeEngine.ProceduralTexturingYOffset" );
		info.LightNormalX = Float( sf, "LightNormal.X" );
		info.LightNormalY = Float( sf, "LightNormal.Y" );
		info.LightNormalZ = Float( sf, "LightNormal.Z" );
		info.WaterStartX  = Float( sf, "WaterStartPos.X" );
		info.WaterStartY  = Float( sf, "WaterStartPos.Y" );
		info.WaterStartZ  = Float( sf, "WaterStartPos.Z" );

		var costumes = new List<TpiAdvisorCostume>();
		for ( int i = 0; ; i++ )
		{
			if ( !Has( sf,$"ThemeAdvisorCostumes[{i}].AddOns" ) &&
			     !Has( sf,$"ThemeAdvisorCostumes[{i}].SubOffs" ) ) break;
			costumes.Add( new TpiAdvisorCostume
			{
				AddOns = Int( sf, $"ThemeAdvisorCostumes[{i}].AddOns" ),
				SubOffs = Int( sf, $"ThemeAdvisorCostumes[{i}].SubOffs" ),
			} );
		}
		info.AdvisorCostumes = costumes.ToArray();

		var challenges = new List<int>();
		for ( int i = 0; ; i++ )
		{
			var key = $"ChallengesInThisLevel[{i}].ChallengeType";
			if ( !Has( sf,key ) ) break;
			challenges.Add( Int( sf, key ) );
		}
		info.ChallengeTypes = challenges.ToArray();

		var loans = new List<TpiLoanInfo>();
		// Loans are sparse (indices 1,3,4,6…) so scan all pairs
		foreach ( var pair in sf.Entries )
		{
			if ( pair.Key.StartsWith( "LoanInfo[", StringComparison.OrdinalIgnoreCase ) &&
			     pair.Key.EndsWith( "].Lendername", StringComparison.OrdinalIgnoreCase ) )
			{
				var idxStr = pair.Key.Substring( 9, pair.Key.IndexOf( ']' ) - 9 );
				if ( int.TryParse( idxStr, out int idx ) &&
				     int.TryParse( pair.Value, out int name ) )
					loans.Add( new TpiLoanInfo { Index = idx, LenderName = name } );
			}
		}
		info.Loans = loans.ToArray();
	}

	private static void ParseHoardings( OpenTP.SettingsFile sf, TpiLevelInfo info )
	{
		var clicks = new List<TpiHoardingClick>();
		for ( int i = 0; ; i++ )
		{
			string xKey = $"HoardingClicks[{i}].Y";
			string yKey = $"HoardingClicks[{i}].X";
			if ( !Has( sf, xKey ) || !Has( sf, yKey ) )
				break;

			clicks.Add( new TpiHoardingClick
			{
				X = Int( sf, xKey ),
				Y = Int( sf, yKey ),
			} );
		}

		info.HoardingClicks = clicks.ToArray();
	}

	// ─────────────────────────────────────────────────────────────────────────
	// SAM → TpiMissionInfo
	// ─────────────────────────────────────────────────────────────────────────

	private static TpiMissionInfo ParseMission( OpenTP.SettingsFile sf )
	{
		var m = new TpiMissionInfo
		{
			Number               = Int( sf, "Info.Number" ),
			NoResearch           = Bool( sf, "Info.NoResearch" ),
			TechLevelNewMaxGroup = Int( sf, "TechLevel.NewMaxGroup" ),
			TechLevelTheme       = Int( sf, "TechLevel.Theme" ),
			ObstacleOpenedId     = Int( sf, "Completion.ObstacleOpened" ),
			LoadNewHoardings     = Bool( sf, "Completion.LoadNewHoardings" ),
			EndingTheme          = Int( sf, "Completion.EndingTheme" ),
			EndOfGame            = Bool( sf, "Completion.EndOfGame" ),
			RequiredPromotion    = Int( sf, "Promotion.Number" ),
			RequiredChallengeTheme = Int( sf, "RequiredChallenges.Theme" ),
			RequiredChallengeCount = Int( sf, "RequiredChallenges.Number" ),
			RequiredGoldenTickets = Int( sf, "Obstacle.GoldenTickets" ),
		};

		var stats = new List<TpiExitStatistic>();
		for ( int i = 0; ; i++ )
		{
			if ( !Has( sf,$"ExitStatistic[{i}].Type" ) ) break;
			stats.Add( new TpiExitStatistic
			{
				Type        = Int( sf, $"ExitStatistic[{i}].Type" ),
				InTheme     = Int( sf, $"ExitStatistic[{i}].InTheme" ),
				TargetValue = Int( sf, $"ExitStatistic[{i}].TargetValue" ),
				TargetTime  = Int( sf, $"ExitStatistic[{i}].TargetTime" ),
			} );
		}
		m.ExitStatistics = stats.ToArray();

		if ( Has( sf,"Obstacle.Type" ) )
		{
			var obstStaff = new List<TpiObstacleStaff>();
			for ( int i = 0; ; i++ )
			{
				if ( !Has( sf,$"ObstacleStaff[{i}].Ability" ) ) break;
				obstStaff.Add( new TpiObstacleStaff
				{
					Ability   = Int( sf, $"ObstacleStaff[{i}].Ability" ),
					StaffType = Int( sf, $"ObstacleStaff[{i}].StaffType" ),
					Number    = Int( sf, $"ObstacleStaff[{i}].Number" ),
				} );
			}
			m.BlockingObstacle = new TpiMissionObstacle
			{
				Type           = Int( sf, "Obstacle.Type" ),
				InTheme        = Int( sf, "Obstacle.InTheme" ),
				ResearchEffort = Int( sf, "Obstacle.ResearchEffort" ),
				GoldenTickets  = Int( sf, "Obstacle.GoldenTickets" ),
				Staff          = obstStaff.ToArray(),
			};
		}

		for ( int i = 0; ; i++ )
		{
			if ( !Has( sf,$"BoundaryClicks[{i}].X" ) ) break;
			int x = Int( sf, $"BoundaryClicks[{i}].X" );
			int y = Int( sf, $"BoundaryClicks[{i}].Y" );
			if ( x == 512 && y == 512 ) break; // sentinel
			m.BoundaryClicks.Add( (x, y) );
		}

		return m;
	}

	// ─────────────────────────────────────────────────────────────────────────
	// Helpers
	// ─────────────────────────────────────────────────────────────────────────

	private static OpenTP.SettingsFile? ReadObjectSettingsFile( string vfsPath, string objectRawText )
	{
		string mergedText = objectRawText;
		var categoryDefaultsText = ReadCategoryDefaultsRawText( vfsPath );
		if ( !string.IsNullOrWhiteSpace( categoryDefaultsText ) )
			mergedText = $"{objectRawText}\n{categoryDefaultsText}";

		return ParseSettingsText( mergedText );
	}

	private static string? ReadCategoryDefaultsRawText( string objectVfsPath )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		string objectDir = GetParentVfsPath( objectVfsPath );
		string categoryDir = GetParentVfsPath( objectDir );
		if ( string.IsNullOrEmpty( categoryDir ) )
			return null;

		string absCategoryDir = fs.GetAbsolutePath( categoryDir );
		if ( !Directory.Exists( absCategoryDir ) )
			return null;

		var categoryDefaultsPath = ResolveCategoryDefaultsPath( absCategoryDir, objectVfsPath );
		if ( categoryDefaultsPath == null )
			return null;

		string categoryDefaultsVfsPath = fs.GetRelativePath( categoryDefaultsPath ).TrimStart( '/' );
		return ReadRawText( categoryDefaultsVfsPath );
	}

	private static string? ResolveCategoryDefaultsPath( string absCategoryDir, string objectVfsPath )
	{
		var files = Directory.GetFiles( absCategoryDir, "*.sam", OpenTP.GameFolders.AnyCase );
		if ( files.Length == 0 )
			return null;
		if ( files.Length == 1 )
			return files[0];

		string categoryName = Path.GetFileName( absCategoryDir );
		string objectStem = Path.GetFileNameWithoutExtension( objectVfsPath );
		string objectFolder = Path.GetFileName( GetParentVfsPath( objectVfsPath ) );

		foreach ( string preferredBaseName in GetCategoryDefaultBaseNames( categoryName ) )
		{
			var preferred = Array.Find( files, file =>
				string.Equals( Path.GetFileNameWithoutExtension( file ), preferredBaseName, StringComparison.OrdinalIgnoreCase ) );
			if ( preferred != null )
				return preferred;
		}

		var nonObjectSpecific = Array.FindAll( files, file =>
		{
			string stem = Path.GetFileNameWithoutExtension( file );
			return !string.Equals( stem, objectStem, StringComparison.OrdinalIgnoreCase )
			    && !string.Equals( stem, objectFolder, StringComparison.OrdinalIgnoreCase );
		} );

		if ( nonObjectSpecific.Length == 1 )
			return nonObjectSpecific[0];

		return nonObjectSpecific.Length > 0 ? nonObjectSpecific[0] : files[0];
	}

	private static string[] GetCategoryDefaultBaseNames( string categoryName )
	{
		string normalized = categoryName.Replace( "\\", "/" ).TrimEnd( '/' );
		normalized = Path.GetFileName( normalized );
		return normalized.ToLowerInvariant() switch
		{
			"rides" => new[] { "Rides", "rides" },
			"shops" => new[] { "Shops", "shops" },
			"sideshow" => new[] { "SideShow", "sideshow", "sideshows" },
			"features" => new[] { "Features", "features" },
			"facilities" => new[] { "facilities", "Facilities" },
			"upgrades" => new[] { "Upgrades", "upgrades" },
			_ => new[] { categoryName },
		};
	}

	private static string GetParentVfsPath( string vfsPath )
	{
		if ( string.IsNullOrEmpty( vfsPath ) )
			return "";

		var normalized = vfsPath.Replace( '\\', '/' ).TrimEnd( '/' );
		int slash = normalized.LastIndexOf( '/' );
		return slash >= 0 ? normalized[..slash] : "";
	}

	private static OpenTP.SettingsFile? ParseSettingsText( string rawText )
	{
		try
		{
			var bytes = Encoding.ASCII.GetBytes( rawText );
			using var stream = new MemoryStream( bytes );
			return new OpenTP.SettingsFile( stream );
		}
		catch
		{
			return null;
		}
	}

	// 0041b320 / 00418f60 bind Standard.sam descriptors 583/584 to 00a034d4.
	internal static uint? FirstHourMinutes( string level )
	{
		string? value = ReadSettingsFile( $"levels/{level}/Standard.sam" )?["FirstHour.Minutes"]
			?? ReadSettingsFile( "levels/Standard.sam" )?["FirstHour.Minutes"];
		return uint.TryParse( value, out uint minutes ) ? minutes : null;
	}

	internal static (OpenTP.Simulation.World.WorldGlobalTargets? Targets,
		OpenTP.Simulation.World.WorldSecurityEffect? Guard, OpenTP.Simulation.World.WorldSecurityEffect? Camera)
		LoadWorldGlobalTickets()
	{
		var sf = ReadSettingsFile( "levels/Standard.sam" );
		if ( sf == null ) return default;
		OpenTP.Simulation.World.WorldSecurityEffect? Effect( int index ) =>
			byte.TryParse( sf[$"RegionFX[{index}].Radius"], out byte radius ) &&
			short.TryParse( sf[$"RegionFX[{index}].Security"], out short security )
				? new( radius, security ) : null;
		OpenTP.Simulation.World.WorldGlobalTargets? targets = null;
		if ( int.TryParse( sf["GoldenTicketGlobal.CoasterHeight"], out int height ) &&
			int.TryParse( sf["GoldenTicketGlobal.GokartExcitement"], out int excitement ) &&
			int.TryParse( sf["GoldenTicketGlobal.WaterLength"], out int length ) &&
			int.TryParse( sf["GoldenTicketGlobal.MinCellsCovered"], out int cells ) )
			targets = new( height, excitement, length, cells );
		return (targets, Effect( 3 ), Effect( 4 ));
	}

	internal static OpenTP.Simulation.World.WorldTicketTargets? LoadWorldTicketTargets( string level )
	{
		var sf = ReadSettingsFile( $"levels/{level}/Standard.sam" );
		if ( sf == null || !int.TryParse( sf["GoldenTicketLocal.Visitors"], out int visitors ) ||
			!int.TryParse( sf["GoldenTicketLocal.PeopleInPark"], out int people ) ||
			!int.TryParse( sf["GoldenTicketLocal.Happiness"], out int happiness ) ||
			!int.TryParse( sf["GoldenTicketLocal.AtLeastThisManyHappyPeople"], out int needed ) ||
			!int.TryParse( sf["GoldenTicketLocal.ProfitYear"], out int profit ) ) return null;
		// An older custom level can lack the historical targets. Keep its other awards.
		if ( !int.TryParse( sf["GoldenTicketLocal.RecentVisitors"], out int recent ) ||
			!int.TryParse( sf["GoldenTicketLocal.RecentVisitorMonths"], out int months ) )
			return new( visitors, people, happiness, needed, profit );
		return new( visitors, people, happiness, needed, profit, recent, months );
	}

	internal static OpenTP.Simulation.Weather.IncWeatherSettings? LoadIncWeather( string level )
	{
		var shared = ReadSettingsFile( "levels/Standard.sam" );
		var park = ReadSettingsFile( $"levels/{level}/Standard.sam" );
		return shared == null || park == null ? null :
			OpenTP.Simulation.Weather.IncWeatherSettings.ReadSam( key => park[key] ?? shared[key] );
	}

	private static OpenTP.SettingsFile? ReadSettingsFile( string vfsPath )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( vfsPath ) ) return null;
		try
		{
			var stream = fs.OpenRead( vfsPath );
			return new OpenTP.SettingsFile( stream );
		}
		catch { return null; }
	}

	// The simulation follows Theme Park Inc's rules. World's shared settings win where they
	// exist; Inc's fill the keys World does not have (staff agencies, wages, visitor matching).
	private static OpenTP.SettingsFile? ReadSharedSettings()
	{
		var shared = ReadSettingsFile( "levels/Standard.sam" );
		if ( shared != null && ReadIncSharedText() is { } text )
			shared.Entries.AddRange( new OpenTP.SettingsFile( new System.IO.MemoryStream(
				System.Text.Encoding.ASCII.GetBytes( text ) ) ).Entries );
		return shared;
	}

	private static string? ReadIncSharedText()
	{
		if ( GameData.DataDirectory( OpenTP.GameTitle.Inc ) is not { } data )
			return null;
		var path = OpenTP.GameFolders.Resolve( data, "levels/Standard.sam" );
		return System.IO.File.Exists( path ) ? System.IO.File.ReadAllText( path ) : null;
	}

	private static string? ReadRawText( string vfsPath )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( vfsPath ) ) return null;
		try { return fs.ReadAllText( vfsPath ); }
		catch { return null; }
	}

	/// <summary>
	/// Extract the multi-line block between the first pair of "---" delimiters
	/// that immediately follows the given key line in raw SAM text.
	/// Returns the raw block content (with newlines) suitable for PlacementValidator.ParseShape().
	/// </summary>
	private static string ParseShapeBlock( string rawText, string key )
	{
		// Find the key line
		int keyIdx = rawText.IndexOf( "\n" + key, System.StringComparison.Ordinal );
		if ( keyIdx < 0 )
			keyIdx = rawText.IndexOf( key, System.StringComparison.Ordinal );
		if ( keyIdx < 0 ) return "";

		// Find the opening "---"
		int open = rawText.IndexOf( "\n---", keyIdx, System.StringComparison.Ordinal );
		if ( open < 0 ) return "";

		// Find the closing "---"
		int close = rawText.IndexOf( "\n---", open + 4, System.StringComparison.Ordinal );
		if ( close < 0 ) return "";

		// Return just the interior lines (no delimiters) in a format ParseShape expects
		var interior = rawText.Substring( open + 1, close - open );
		return interior; // starts with "---\n...\n---" — ParseShape handles the delimiters
	}

	private static string Str( OpenTP.SettingsFile sf, string key )
		=> sf[key] ?? "";

	private static int Int( OpenTP.SettingsFile sf, string key )
	{
		var v = sf[key];
		return v != null && int.TryParse( v, out int n ) ? n : 0;
	}

	private static uint UInt( OpenTP.SettingsFile sf, string key )
	{
		var v = sf[key];
		return v != null && uint.TryParse( v, out uint n ) ? n : 0u;
	}

	private static int IntDef( OpenTP.SettingsFile sf, string key, int defaultValue )
	{
		var v = sf[key];
		return v != null && int.TryParse( v, out int n ) ? n : defaultValue;
	}

	private static float Float( OpenTP.SettingsFile sf, string key )
	{
		var v = sf[key];
		return v != null && float.TryParse( v,
			System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out float f ) ? f : 0f;
	}

	private static bool Bool( OpenTP.SettingsFile sf, string key )
		=> Int( sf, key ) != 0;

	/// <summary>Returns true if the key exists in the settings file.</summary>
	private static bool Has( OpenTP.SettingsFile sf, string key )
		=> sf[key] != null;
}
