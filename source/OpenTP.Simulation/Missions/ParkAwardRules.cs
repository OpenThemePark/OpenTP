using System;

namespace OpenTP.Simulation.Missions;

/// <summary>Fields used by the Inc award scans. Type is the tile's +08, Littered
/// means +30 != 0. ObjectType is +08 on the object record resolved by 005c17b0.
/// LinkedObjectType is +08 on its +10 link, or zero when absent.</summary>
public readonly record struct ParkAwardTile( byte Type, bool Littered = false, byte ObjectType = 0, byte LinkedObjectType = 0 )
{
	// 005b56bd..005b56f2 and 005b8ea9..005b8ede. 0067f890 follows at
	// most one link (00685760, 006856d0), with no walker flag check.
	public bool Covered => Type is 9 or 10 or 4 or 21 ||
		(ObjectType is 12 or 17 ? LinkedObjectType : ObjectType) is 11 or 13 or 16 or 18 or 25;

	// 005b8115..005b8151: a littered cell still counts after its path is removed.
	public bool HygieneCell => Type is 1 or 3 or 9 || Littered;

	// Info.Shape, 00419f6b..00419f86 and 0041aeb6..0041aef8, table 0098df88.
	// Project only onto the survey copy. '+' and '#' represent the object layer.
	public ParkAwardTile WithShape( char symbol ) => symbol switch
	{
		'*' => this with { Type = 4 },
		'8' or '6' or '2' or '4' => this with { Type = 9 },
		'N' or 'E' or 'S' or 'W' => this with { Type = 10 },
		'@' => this with { Type = 1 },
		'Q' => this with { Type = 3 },
		'+' => this with { ObjectType = 11 },
		'#' => this with { ObjectType = 16 },
		'D' or '<' or '>' => this with { Type = 23 },
		'O' or 'I' => this with { Type = 27 },
		_ => this,
	};
}

public readonly record struct ParkAwardMeasures( int CoveredCells, int FeatureArea, int HygieneCells, int LitteredCells )
{
	public SecurityCoverage Security { get; init; }

	// 005b8161..005b817b, 00606c61: truncate the dirty percentage first.
	public int Hygiene => 100 - (HygieneCells == 0 ? 0 : 100 * LitteredCells / HygieneCells);

	// 005b5769..005b5783. An incomplete projection can have no covered cells.
	public int Decoration => CoveredCells == 0 ? 0 : 100 * FeatureArea / CoveredCells;

	// levels/Standard.sam ParkAward.Hygiene, HygieneMinParkSize and Decoration.
	// 00606c61..00606cc7: slot 2 checks both thresholds, slot 3 only its own.
	public bool EarnsHygiene => Hygiene >= 90 && CoveredCells >= 1000;
	public bool EarnsDecoration => Decoration >= 15;
}

public static class ParkAwardRules
{
	// 005b572c..005b5747: placed attractions with config +600 == 3.
	// 005df700 multiplies the dimensions of +1c, including gaps in the shape.
	public static int FeatureArea( int whichUiType, int width, int height )
		=> whichUiType == 3 ? width * height : 0;

	// 005b5680 and 005b8e70 count each covered tile once. Combine their
	// identical scans with 005b80d0's separate litter/path denominator.
	public static ParkAwardMeasures Measure( ReadOnlySpan<ParkAwardTile> tiles, int featureArea )
	{
		int covered = 0, hygiene = 0, littered = 0;
		foreach ( var tile in tiles )
		{
			if ( tile.Covered ) covered++;
			if ( tile.HygieneCell ) hygiene++;
			if ( tile.Littered ) littered++;
		}
		return new( covered, featureArea, hygiene, littered );
	}
}
