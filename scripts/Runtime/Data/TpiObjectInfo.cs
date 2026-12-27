/// <summary>
/// Data model for a TPI placeable game object loaded from a .sam file.
/// Covers all object types: rides, shops, facilities, features, sideshows,
/// obstacles, and upgrades.  No Godot dependencies — pure data.
///
/// See docs/formats/sam.md for the canonical SAM summary and docs/archive/sam_reference.md for the raw key catalog.
/// </summary>
public class TpiObjectInfo
{
	/// <summary>Quarter turns given to this placement (0-3), about the cursor tile.</summary>
	public int PlacementTurns { get; private set; }

	/// <summary>The same object, turned for one placement.</summary>
	public TpiObjectInfo Turned( int turns )
	{
		var copy = (TpiObjectInfo)MemberwiseClone();
		copy.PlacementTurns = ( turns % 4 + 4 ) % 4;
		return copy;
	}

	// ── Identity ─────────────────────────────────────────────────────────────
	public int    Id           { get; set; }
	public string Name         { get; set; } = "";
	public string Category     { get; set; } = ""; // "ride"|"shop"|"facility"|"feature"|"obstacle"|"sideshow"|"upgrade"

	// ── Placement / footprint ─────────────────────────────────────────────────
	/// <summary>Multi-line shape grid between --- delimiters. See sam_reference.md for char meanings.</summary>
	public string Shape              { get; set; } = "";
	public string Hoarding           { get; set; } = ""; // ASCII-art 2D-map border template
	public int    MapOffsetX         { get; set; }
	public int    MapOffsetY         { get; set; }
	public bool   HasEngineMapOffsetOverride { get; set; }
	public int    EngineMapOffsetX   { get; set; }
	public int    EngineMapOffsetY   { get; set; }
	public int    FootprintWidth     { get; set; }  // EngineFootprintWidthOverride
	public int    FootprintHeight    { get; set; }  // EngineFootprintHeightOverride
	public int    OverwritePriority  { get; set; }  // 0=not overwritable

	// ── Behaviour flags ───────────────────────────────────────────────────────
	public bool IsChoosable        { get; set; }
	public bool HasQueue           { get; set; }
	public bool IsObstacle         { get; set; }
	public bool IsOutsideFeature   { get; set; }
	public bool IsSpecial          { get; set; }
	public int  BreakBelow         { get; set; }  // RideBreakDown.WarnPlayer
	public float? BreakdownImminent { get; set; }  // RideBreakDown.Imminent (+0x3c8)
	public bool IsPhotoBooth       { get; set; }
	public bool IsUsable           { get; set; }
	public bool IsFoodAndDrinkShop { get; set; }
	public bool DontApplyOffset    { get; set; }  // animation is world-relative (fixed items: gates, bus)
	public bool GotoExitMode       { get; set; }  // enters exit mode immediately on placement
	public bool RunsContinuously   { get; set; }  // ride never stops between visitor sessions
	public bool IsCameraPath       { get; set; }  // obstacle that visitors won't avoid, used for scripted camera paths
	/// <summary>Info.GateTo: the park a gate obstacle leads to (1 science, 2 water, 3 arabian).</summary>
	public int  GateTo             { get; set; }
	public int  WhichUiType        { get; set; }  // 0=rides, 1=shops, 2=sideshows, 3=features, 4=hidden, 5=facilities
	public int  GenderSpecific     { get; set; }  // 0=any, 1=boys, 2=girls
	public int  RideTypeStringIndex { get; set; } // index into localised ride-type strings
	public int  DurationUnit       { get; set; }  // 0=default, 1=ticks, 2=seconds, 3=minutes
	/// <summary>
	/// Controls which animation family the attraction-menu 3D preview uses.
	/// Verified asset comments/companions: "m" = main loop / moving, "c" = construct.
	/// Runtime companion families also commonly use "i" for installation.
	/// "x" is still not fully decoded.
	/// </summary>
	public string PreviewAnimType  { get; set; } = "m";

	/// <summary>1-based index of the compact animation to play as the preview loop.</summary>
	public int  PreviewAnimNum     { get; set; }
	public string WhichUiTypeLabel => DescribeWhichUiType( WhichUiType );
	public string PreviewAnimTypeLabel => DescribePreviewAnimType( PreviewAnimType );
	public string PreviewAnimTypeDisplay => $"{PreviewAnimType} ({PreviewAnimTypeLabel})";

	public static string DescribeWhichUiType( int value ) => value switch
	{
		0 => "rides",
		1 => "shops",
		2 => "sideshows",
		3 => "features",
		4 => "not shown in UI",
		5 => "facilities",
		_ => $"unknown ({value})",
	};

	public static string DescribePreviewAnimType( string? value )
	{
		string normalized = NormalizeSamString( value, "m" );
		return DescribeAnimationFamilyMarker( normalized );
	}

	public static string DescribeAnimationFamilyMarker( string? value )
	{
		string normalized = NormalizeSamString( value ).ToLowerInvariant();
		return normalized switch
		{
			"m" => "main loop / moving",
			"c" => "construct animation",
			"i" => "installation",
			"x" => "observed in assets, meaning not yet confirmed",
			_ => "meaning not yet confirmed",
		};
	}

	public static string NormalizeSamString( string? value, string defaultValue = "" )
	{
		if ( string.IsNullOrWhiteSpace( value ) )
			return defaultValue;

		return value.Trim().Trim( '"' );
	}

	// ── Particles ─────────────────────────────────────────────────────────────
	public int CreateParticleEffect  { get; set; }
	public int DestroyParticleEffect { get; set; }

	// ── Economy ───────────────────────────────────────────────────────────────
	public int ExpectedPrice   { get; set; }
	public int AttractionValue { get; set; }
	/// <summary>Whether the object's own file sets AttractionValue; the category file does otherwise.</summary>
	public bool HasAttractionValue { get; set; }
	/// <summary>Days a new-attraction bonus lasts, per step; null when the category file sets it.</summary>
	public int? NewAttractionDecayTime { get; set; }
	public int WorkingLife     { get; set; }  // wear threshold before breakdown

	// ── Research ──────────────────────────────────────────────────────────────
	public int ResearchGroup    { get; set; }
	public int ResearchType     { get; set; }
	public int ResearchCategory { get; set; }
	public int ResearchLinkedWith { get; set; }

	// ── Visitor generation weights ─────────────────────────────────────────────
	public int KidScorePct         { get; set; } = 100;
	public int ParentScorePct      { get; set; } = 100;
	public int GrandparentScorePct { get; set; } = 100;

	// ── Weather modifiers ────────────────────────────────────────────────────
	public TpiWeatherModifier Weather { get; set; } = new();

	// ── Usage / visitor interaction ──────────────────────────────────────────
	public TpiUsageInfo Usage { get; set; } = new();

	// ── Upgrade levels (base + up to 2 upgrades = indices 0–2) ───────────────
	public TpiUpgradeLevel[] Upgrades { get; set; } = System.Array.Empty<TpiUpgradeLevel>();

	// ── Attraction bonuses per upgrade level ─────────────────────────────────
	public int[] AttractionBonus { get; set; } = System.Array.Empty<int>();

	// ── Track/bumper (rides with vehicle tracks) ──────────────────────────────
	public TpiBumperInfo? Bumper { get; set; }

	// ── Supplemental meshes ───────────────────────────────────────────────────
	public string[] SupplementalMeshes { get; set; } = System.Array.Empty<string>();

	// ── Required staff ────────────────────────────────────────────────────────
	public int[] SpecialSkills { get; set; } = System.Array.Empty<int>();
	public TpiStaffRequirement[] RequiredStaff { get; set; } = System.Array.Empty<TpiStaffRequirement>();

	// ── Obstacle data (IsObstacle=true only) ─────────────────────────────────
	public TpiObstacleData? Obstacle { get; set; }

	// ── Upgrade addon data ────────────────────────────────────────────────────
	public TpiAddonInfo? Addon { get; set; }
}

// ─────────────────────────────────────────────────────────────────────────────

public class TpiWeatherModifier
{
	public int  RainPercentage      { get; set; } = 100;
	public int  SnowPercentage      { get; set; } = 100;
	public int  StormPercentage     { get; set; } = 100;
	public int  HeatWavePercentage  { get; set; } = 100;
	public bool ClosedDuringRain    { get; set; }
	public bool ClosedDuringSnow    { get; set; }
}

public class TpiUsageInfo
{
	// Pricing
	public int InitPricePerUse { get; set; }
	public int InitCostOfGoods { get; set; }

	// Capacity / timing
	public int MinCapacity           { get; set; }
	public int MaxCapacity           { get; set; }
	public int MinDuration           { get; set; }
	public int MaxDuration           { get; set; }
	public int MaxSpeed              { get; set; }
	public int ExcitementLevel       { get; set; } // 0–100
	public int NumSimultAnims        { get; set; } = 1;
	public int GoldenTicketCost      { get; set; }

	// Entry/exit tile positions (0.0–1.0 within cell)
	public float EntryCellX { get; set; } = 0.5f;
	public float EntryCellY { get; set; } = 0.5f;
	public float ExitCellX  { get; set; } = 0.5f;
	public float ExitCellY  { get; set; } = 0.5f;

	// Behaviour flags
	public bool RideHandlesSprite { get; set; }  // RSE script controls visitor sprite
	public bool RequiresTeleport  { get; set; }  // visitor teleports to entry
	public bool IsIndoors         { get; set; }  // more attractive in bad weather
	public bool ConstrainCamera   { get; set; }
	public bool RequiresWatering  { get; set; }  // needs gardener
	public bool SingleInstance    { get; set; }  // only one allowed per park
	public bool ThinkingSpace     { get; set; }  // boosts research
	public bool ChillsYouOut      { get; set; }  // staff rest/morale (staff room)
	public bool ProvidesRelief    { get; set; }  // toilet
	public bool HoldsLitter       { get; set; }  // litter bin
	public bool ProvidesSecurity  { get; set; }  // security camera / guard booth
	public bool IsInfoDesk        { get; set; }

	// Shop type and visitor stat effects
	public int ShopType          { get; set; }  // 0=info, 1=gift, 2=food, 4=drinks, 6=balloon, 7=photo
	public int ThirstEffect      { get; set; }
	public int HungerEffect      { get; set; }
	public int VomitEffect       { get; set; }
	public int HappinessEffect   { get; set; }
	public int LitterEffect      { get; set; }
	public int ToiletEffect      { get; set; }
	public int AppearanceEffect  { get; set; }  // e.g. 1 = give visitor a balloon
	public int SpecialIngredient { get; set; }  // 0=none, 2=salt, 3=ice

	// Sideshow gambling
	public int  InitChanceOfLosing { get; set; }  // % chance visitor loses
	public int  RipOffOK           { get; set; }  // happiness penalty threshold
}

public class TpiUpgradeLevel
{
	public int CostOfUpgrade           { get; set; }
	public int DurationOfUpgrade       { get; set; }
	public int CostOfResearch          { get; set; }
	public int InitCapacity            { get; set; }
	public int RedLineCapacity         { get; set; }
	public int QueueWaitTimeConstant   { get; set; }
	public int WearRate                { get; set; }
	public int RedLineSpeed            { get; set; }
	public int RunningCost             { get; set; }
	public int InitDuration            { get; set; }
	public int InitSpeed               { get; set; }
	public int RedLineDuration         { get; set; }
	public int[] ScrapValueByYear      { get; set; } = new int[4]; // percent of the price given back
}

public class TpiBumperInfo
{
	public int WhichTrackType { get; set; }  // 0=none, 1=car, 2=water
	public int BumperType     { get; set; }
	public int NorthXAdjust   { get; set; }
	public int NorthYAdjust   { get; set; }
	public int EastXAdjust    { get; set; }
	public int EastYAdjust    { get; set; }
	public int SouthXAdjust   { get; set; }
	public int SouthYAdjust   { get; set; }
	public int WestXAdjust    { get; set; }
	public int WestYAdjust    { get; set; }
}

public class TpiStaffRequirement
{
	public int StaffType { get; set; }  // 1=gardener, 3=mechanic, 5=guard
	public int Ability   { get; set; }
}

/// <summary>A moon or planet: where it stands in the sky, its width at that distance, and
/// whether it is drawn over the clouds.</summary>
public sealed record TpiSkyObject( Godot.Vector3 Position, float Size, bool Front, string Filename );

public class TpiObstacleData
{
	public string AfterShape    { get; set; } = "";  // terrain after obstacle cleared
	public int    ShapeOffsetX  { get; set; }
	public int    ShapeOffsetY  { get; set; }
	/// <summary>Obstacle.ReplaceWithID: the object that stands here once this one is cleared.</summary>
	public int    ReplaceWithId { get; set; }
	public int    EntranceX     { get; set; }
	public int    EntranceY     { get; set; }
	public bool   DeleteAfterUse { get; set; }  // cliff/rock disappear after clearing
}

public class TpiAddonInfo
{
	public int  UpgradesId       { get; set; }  // target ride ID (0=any)
	public bool UpgradesAnyRide  { get; set; }
	public int  UpgradeType      { get; set; }  // 1=track section, 2=standalone
	public int  UpgradeDistance  { get; set; }  // max tile distance from main ride
}
