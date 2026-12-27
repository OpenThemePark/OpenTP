using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenTP;

/// <summary>
/// The restorable part of a park. Filled from an original TPWS by <see cref="TpwsParkReader"/>
/// or from the running park, and stored as JSON in OpenTP's own .otpsave files.
/// Tiles are grid coordinates.
/// </summary>
public sealed class ParkSnapshot
{
	public const string Extension = ".otpsave";
	public const int CurrentVersion = 2;

	public int Version { get; set; } = CurrentVersion;
	/// <summary>Park directory name, "science", "water"...</summary>
	public string Level { get; set; } = "";
	/// <summary>ParkMap turn counter (mGameTick); the calendar derives from it.</summary>
	public uint Turn { get; set; }
	/// <summary>Optional Inc forecast. Absent in TPWS, old saves and World.</summary>
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public JsonElement? IncWeather { get; set; }
	/// <summary>Inc mFirstHourTime (0074e124), shared when travelling between parks.</summary>
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public uint? FirstHourTime { get; set; }
	/// <summary>Inc stats+22860 (005add2f), elapsed FILETIME ticks in this park.</summary>
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public long? LastStaffHireTicks { get; set; }
	/// <summary>Last ordinary Gates.RSE request. Original saves do not supply this field.</summary>
	public bool? GateOpenRequested { get; set; }
	public SavedAccount Account { get; set; } = new();
	/// <summary>World fence extensions in purchase order. Absent for the original perimeter and older files.</summary>
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public List<SavedLandPurchase>? LandPurchases { get; set; }
	public List<SavedTile> Paths { get; set; } = new();
	public List<SavedObject> Objects { get; set; } = new();
	// The simulation owns the schema. OpenTP.Files must also read TPWS without it.
	public JsonElement? VisitorState { get; set; }
	public List<SavedStaff> Staff { get; set; } = new();

	/// <summary>OpenTP campaign flags and counters. Absent in original TPWS and version 1.</summary>
	public List<SavedMissionValue>? Campaign { get; set; }

	public void WriteTo( string path ) => AtomicSave.Write( path, stream => JsonSerializer.Serialize( stream, this,
		new JsonSerializerOptions { WriteIndented = true } ) );

	public string ToJson() => JsonSerializer.Serialize( this, new JsonSerializerOptions { WriteIndented = true } );

	// Keep the legacy fixed sites readable. World movable stations are island-specific.
	private static bool SupportsCircuit( string level, int typeId ) =>
		typeId is 1160 or 3150 ||
		(level.ToLowerInvariant(), typeId) is ("jungle", 1150) or ("hallow", 2150 or 2160) or ("space", 3160) or ("fantasy", 4150 or 4160);

	public static ParkSnapshot FromJson( string json )
	{
		using var document = JsonDocument.Parse( json );
		if ( document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty( "Version", out _ ) )
			throw new InvalidDataException( "Missing save version." );
		var snapshot = document.RootElement.Deserialize<ParkSnapshot>()
			?? throw new InvalidDataException( "Empty save." );
		if ( snapshot.Version is not (1 or CurrentVersion) )
			throw new InvalidDataException( $"Unsupported save version {snapshot.Version}." );
		if ( string.IsNullOrWhiteSpace( snapshot.Level ) || snapshot.Account?.Loans == null ||
			snapshot.Paths == null || snapshot.Objects == null || snapshot.Staff == null ||
			snapshot.Objects.Any( obj => obj?.Queue == null ||
				!SavedTrackAddon.Valid( snapshot.Level, obj ) ||
				obj.Circuit is { } route && (!SupportsCircuit( snapshot.Level, obj.TypeId ) || obj.Track != null ||
					route.Count is < 3 or > 1025 || route.Any( c => c.X is < 0 or >= 127 || c.Y is < 0 or >= 127 )) ||
				obj.Track is { } track && (track.Pylons == null || track.Pylons.Contains( null! )) ) ||
			snapshot.Staff.Any( s => s == null || s.Motivation is < 0f or > 100f ||
				s.Happiness.HasValue != s.Energy.HasValue ||
				s.Happiness is < 0f or > 100f || s.Energy is < 0f or > 100f ||
				s.Happiness.HasValue && (s.AgencyTier is < 0 or > 3 || GameFolders.TitleOfLevel( snapshot.Level ) == GameTitle.World) ) || snapshot.Account.Loans.Contains( null! ) ||
			snapshot.Campaign?.Any( item => item == null || string.IsNullOrEmpty( item.Section ) || string.IsNullOrEmpty( item.Key ) ) == true )
			throw new InvalidDataException( "Incomplete park save." );
		if ( snapshot.LandPurchases is { } land &&
			(land.Count > 64*64 || GameFolders.TitleOfLevel( snapshot.Level ) != GameTitle.World ||
			string.Equals( snapshot.Level, "lobby", StringComparison.OrdinalIgnoreCase ) ||
			land.Any( rectangle => !rectangle.ValidBounds() )) )
			throw new InvalidDataException( "Invalid World land purchase." );
		return snapshot;
	}
}

/// <summary>Two top-left 2x2 fence anchors in native park coordinates (column, row).</summary>
public readonly record struct SavedLandPurchase( int FirstColumn, int FirstRow, int LastColumn, int LastRow )
{
	// tp.exe 00525c60..00525d00 and 00531b15..00531b5f. The loaded level
	// also checks the actual park extents, gate parity and perimeter.
	public bool ValidBounds() => FirstColumn is >= 0 and <= 126 && FirstRow is >= 0 and <= 125 &&
		LastColumn is >= 0 and <= 126 && LastRow is >= 0 and <= 125 &&
		Math.Abs( LastColumn - FirstColumn ) > 2 && Math.Abs( LastRow - FirstRow ) > 2 &&
		((LastColumn - FirstColumn) & 1) == 0 && ((LastRow - FirstRow) & 1) == 0;
}

public sealed record SavedMissionValue( string Section, string Key, int Value, bool IsBoolean );

public readonly record struct SavedTile( int X, int Y );

public sealed class SavedAccount
{
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public SavedFinanceHistory? IncHistory { get; set; }

	public int Balance { get; set; }
	public int AdmissionFee { get; set; }
	public int LastBalance { get; set; }
	public int TurnEnteredRed { get; set; }
	public int ProfitThisYear { get; set; }
	public List<SavedLoan> Loans { get; set; } = new();
}

public sealed record SavedFinanceMonth( int Income, int Spending, int Takings );
public sealed record SavedFinanceHistory( SavedFinanceMonth Current, SavedFinanceMonth? Closed, bool Partial );

/// <summary>Field order of the loan entries in BankAccount_Serialize (005bfd50).</summary>
public sealed record SavedLoan(
	int Available, int Amount, int AprPercent, int RepaymentPeriod,
	int MonthlyRepayment, int Bought, int MonthsRepaid, int LenderNameIndex );

public sealed class SavedObject
{
	/// <summary>World decorative features only. Elapsed FILETIME ticks when built, for the resale rate.</summary>
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
	public long? WorldBuiltAtTicks { get; set; }

	/// <summary>Info.Id of the object's .sam file.</summary>
	public int TypeId { get; set; }
	/// <summary>Tile of the shape's first column and bottom row, before the angle turns it.</summary>
	public SavedTile TopLeft { get; set; }
	/// <summary>OpenTP placement anchor of the ride this photo booth belongs to.</summary>
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
	public SavedTile? PhotoParent { get; set; }
	/// <summary>Degrees as the original counts them: 0, 90, 180 or 270.</summary>
	public int Angle { get; set; }
	/// <summary>Entrance and exit door tiles, inside the footprint.</summary>
	public SavedTile? Entrance { get; set; }
	public SavedTile? Exit { get; set; }
	/// <summary>Queue tiles from the entrance outwards.</summary>
	public List<SavedTile> Queue { get; set; } = new();
	/// <summary>The queue stops short of the paths: a path beside its end is not joined to it.</summary>
	public bool QueueOpen { get; set; }
	/// <summary>A track ride's pylons, null for other objects.</summary>
	public SavedTrack? Track { get; set; }
	/// <summary>Ordered section origins in native X/Y, including both station tiles.</summary>
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
	public List<SavedTile>? Circuit { get; set; }
	/// <summary>Attached World extras, in purchase order. Section is the first occupied section in travel order.</summary>
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public List<SavedTrackAddon>? TrackAddons { get; set; }
}

public sealed class SavedTrack
{
	/// <summary>Inc mPrebuiltTrackEdited (+3f) and mBeenAroundAtLeastAMonth (+40).</summary>
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
	public bool Edited { get; set; }
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault )]
	public bool BeenAroundAtLeastAMonth { get; set; }
	/// <summary>First of the three MD2 station markers. A hand-built approach precedes them.</summary>
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
	public int? StationStart { get; set; }
	/// <summary>Whether the loop is linked; an open track has no train.</summary>
	public bool Closed { get; set; }
	public List<SavedPylon> Pylons { get; set; } = new();
}

/// <summary>A pylon, from the ride's anchor tile. No yaw faces it along the rail.</summary>
public sealed record SavedPylon( int X, int Y, int Level, float? Yaw, int Loop = 0 )
{
	/// <summary>A design's own loft, pitch and bank; null on a hand-built pylon.</summary>
	public float? Loft { get; init; }
	public float Pitch { get; init; }
	public float Bank { get; init; }
}

public sealed class SavedStaff
{
	/// <summary>SimulationStaffRole name.</summary>
	public string Role { get; set; } = "";
	public string Name { get; set; } = "";
	public int MonthlyWage { get; set; }
	/// <summary>Inc staff +0x234. Missing in older OpenTP saves, which resume at the hiring value.</summary>
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
	public float? Motivation { get; set; }
	/// <summary>Inc +0x230 and +0x238. The pair is unknown for older OpenTP saves.</summary>
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public float? Happiness { get; set; }
	[JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
	public float? Energy { get; set; }
	public int Experience { get; set; }
	public int AgencyTier { get; set; }
	[System.Text.Json.Serialization.JsonIgnore( Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull )]
	public int? WorldGrade { get; set; }
	public int Ability { get; set; }
	public SavedTile? PatrolPosition { get; set; }
	public SavedTile? PatrolSize { get; set; }
	public JsonElement? Duty { get; set; }
	public int SpriteVariant { get; set; }
	public SavedTile Tile { get; set; }
}
