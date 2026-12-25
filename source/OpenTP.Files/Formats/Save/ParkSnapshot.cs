using System.Text.Json;

namespace OpenTP;

/// <summary>
/// The restorable part of a park. Filled from an original TPWS by <see cref="TpwsParkReader"/>
/// or from the running park, and stored as JSON in OpenTP's own .otpsave files.
/// Tiles are grid coordinates.
/// </summary>
public sealed class ParkSnapshot
{
	public const string Extension = ".otpsave";
	public const int CurrentVersion = 1;

	public int Version { get; set; } = CurrentVersion;
	/// <summary>Park directory name, "science", "water"...</summary>
	public string Level { get; set; } = "";
	/// <summary>ParkMap turn counter (mGameTick); the calendar derives from it.</summary>
	public uint Turn { get; set; }
	public SavedAccount Account { get; set; } = new();
	public List<SavedTile> Paths { get; set; } = new();
	public List<SavedObject> Objects { get; set; } = new();
	public List<SavedStaff> Staff { get; set; } = new();

	public string ToJson() => JsonSerializer.Serialize( this, new JsonSerializerOptions { WriteIndented = true } );

	public static ParkSnapshot FromJson( string json )
	{
		var snapshot = JsonSerializer.Deserialize<ParkSnapshot>( json )
			?? throw new InvalidDataException( "Empty save." );
		if ( snapshot.Version != CurrentVersion )
			throw new InvalidDataException( $"Unsupported save version {snapshot.Version}." );
		return snapshot;
	}
}

public readonly record struct SavedTile( int X, int Y );

public sealed class SavedAccount
{
	public int Balance { get; set; }
	public int AdmissionFee { get; set; }
	public int LastBalance { get; set; }
	public int TurnEnteredRed { get; set; }
	public int ProfitThisYear { get; set; }
	public List<SavedLoan> Loans { get; set; } = new();
}

/// <summary>Field order of the loan entries in BankAccount_Serialize (005bfd50).</summary>
public sealed record SavedLoan(
	int Available, int Amount, int AprPercent, int RepaymentPeriod,
	int MonthlyRepayment, int Bought, int MonthsRepaid, int LenderNameIndex );

public sealed class SavedObject
{
	/// <summary>Info.Id of the object's .sam file.</summary>
	public int TypeId { get; set; }
	/// <summary>Tile of the shape's first column and bottom row, before the angle turns it.</summary>
	public SavedTile TopLeft { get; set; }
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
}

public sealed class SavedTrack
{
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
	public int Experience { get; set; }
	public int AgencyTier { get; set; }
	public int SpriteVariant { get; set; }
	public SavedTile Tile { get; set; }
}
