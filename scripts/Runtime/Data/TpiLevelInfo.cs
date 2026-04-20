/// <summary>
/// Data model for a level's Standard.sam and global.sam files.
/// Contains map geometry info, fixed item positions, weather, engine hints,
/// and the list of challenges available in this level.
/// </summary>
public class TpiLevelInfo
{
	// ── global.sam ────────────────────────────────────────────────────────────
	public bool CanEarnTickets    { get; set; }  // Tickets.CanEarnTicketsInTheme
	public bool CanSpendTickets   { get; set; }  // Tickets.CanSpendTicketsInTheme
	public bool AvailableFromStart { get; set; } // ParkInfo.AvailableFromStart
	public int  GateObjectId      { get; set; }  // ParkName.GateObjectId

	// ── Map geometry (Standard.sam → MapInfo.*) ───────────────────────────────
	public int HeightfieldXStart { get; set; }
	public int HeightfieldYStart { get; set; }
	public int HeightfieldWidth  { get; set; }
	public int HeightfieldHeight { get; set; }
	public int FixedItemOriginX  { get; set; }
	public int FixedItemOriginY  { get; set; }

	// ── Fixed items ───────────────────────────────────────────────────────────
	public TpiTicketBooth[]    TicketBooths { get; set; } = System.Array.Empty<TpiTicketBooth>();
	public TpiFixedItemLayout  FixedItems   { get; set; } = new();

	// ── Staff pool starting grades ────────────────────────────────────────────
	public int AvgGradeHandymen     { get; set; } = 2;
	public int AvgGradeMechanics    { get; set; } = 2;
	public int AvgGradeEntertainers { get; set; } = 2;
	public int AvgGradeGuards       { get; set; } = 2;
	public int AvgGradeResearchers  { get; set; } = 2;

	// ── Seasons / weather ─────────────────────────────────────────────────────
	public TpiSeasonWeather[] Seasons { get; set; } = new TpiSeasonWeather[4];

	// ── Theme engine hints (renderer) ─────────────────────────────────────────
	public int   FogColour                      { get; set; }
	public uint  AmbientLightLevel              { get; set; }
	public uint  DirectionalLightLevel         { get; set; }
	public int   ProceduralTexturingXOffset     { get; set; }
	public int   ProceduralTexturingYOffset     { get; set; }
	public float LightNormalX                   { get; set; }
	public float LightNormalY                   { get; set; }
	public float LightNormalZ                   { get; set; }
	public float WaterStartX                    { get; set; }
	public float WaterStartY                    { get; set; }
	public float WaterStartZ                    { get; set; }

	// ── Advisor costumes ──────────────────────────────────────────────────────
	public TpiAdvisorCostume[] AdvisorCostumes { get; set; } = System.Array.Empty<TpiAdvisorCostume>();
	public TpiHoardingClick[] HoardingClicks { get; set; } = System.Array.Empty<TpiHoardingClick>();

	// ── Challenges available in this level ───────────────────────────────────
	public int[] ChallengeTypes { get; set; } = System.Array.Empty<int>();

	// ── Loans ─────────────────────────────────────────────────────────────────
	public TpiLoanInfo[] Loans { get; set; } = System.Array.Empty<TpiLoanInfo>();
}

public class TpiTicketBooth
{
	public int PosX  { get; set; }
	public int PosY  { get; set; }
	public int Angle { get; set; }  // 0–1024
}

public class TpiFixedItemLayout
{
	public int BusStopAX { get; set; }  public int BusStopAY { get; set; }
	public int BusStopBX { get; set; }  public int BusStopBY { get; set; }
	public int BusStopCX { get; set; }  public int BusStopCY { get; set; }

	public int CrossingBSSideAX { get; set; }  public int CrossingBSSideAY { get; set; }
	public int CrossingBSSideBX { get; set; }  public int CrossingBSSideBY { get; set; }
	public int CrossingParkSideAX { get; set; } public int CrossingParkSideAY { get; set; }
	public int CrossingParkSideBX { get; set; } public int CrossingParkSideBY { get; set; }

	public int EntranceAX { get; set; }  public int EntranceAY { get; set; }
	public int EntranceBX { get; set; }  public int EntranceBY { get; set; }

	public int StrikeAreaStartX { get; set; }  public int StrikeAreaStartY { get; set; }
	public int StrikeAreaSizeX  { get; set; }  public int StrikeAreaSizeY  { get; set; }
}

public class TpiSeasonWeather
{
	public int HeatwavePct { get; set; }  // PercentageChanceForHeatwave
	public int RainPct     { get; set; }  // PercentageChanceForRain
	public int StormPct    { get; set; }  // PercentageChanceForStorm
	public int SnowPct     { get; set; }  // PercentageChanceForSnow
}

public class TpiAdvisorCostume
{
	public int AddOns { get; set; }
	public int SubOffs { get; set; }
}

public class TpiHoardingClick
{
	public int X { get; set; }
	public int Y { get; set; }
}

public class TpiLoanInfo
{
	public int Index      { get; set; }
	public int LenderName { get; set; }  // reference ID into lender string table
}
