using System;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Missions;

/// <summary>Inc 00606ccc..00606d01. Both numerators are unions. A tile in
/// both unions counts for both percentages, truncated independently.</summary>
public readonly record struct SecurityCoverage( int Eligible, int Patrolled, int Protected )
{
	public int PatrolPercent => Eligible == 0 ? 0 : Patrolled * 100 / Eligible;
	public int EffectPercent => Eligible == 0 ? 0 : Protected * 100 / Eligible;
	public bool EarnsSecurity => PatrolPercent + EffectPercent >= 25; // Standard.sam ParkAward.Security
}

/// <summary>Reconstruct only the security field for the current park survey.
/// 005b86c0 rebuilds tile +40, 005d7420 resolves the region's signed short +6.</summary>
public sealed class ParkSecurity
{
	private const int Size = NativeTileEdges.MapSize;
	private readonly bool[] _patrol = new bool[Size * Size];
	private readonly short[] _effect = new short[Size * Size];

	// 0062c900, 005d3b68..005d3b9f. Standard.sam Guard.Min/MaxDetectionRange.
	// Keep the fixed-point intermediate, including the loss at 20000 XP.
	public static int DetectionRange( int experience )
	{
		int weight = (Math.Clamp( experience, 0, 100000 ) << 14) / 100000;
		return ((16384 - weight) * 5 + weight * 10) >> 14;
	}

	public void AddGuard( NativeCell cell, int experience, (NativeCell Min, NativeCell Max)? patrol )
	{
		// 005d326d, 005d3b40, RegionFX[3]. Security uses the guard's range.
		Spread( cell, DetectionRange( experience ), 10 );
		// 0062c5c0 and 0062c490: the full map denotes no assigned patrol.
		if ( patrol is not { } area || (area.Min == new NativeCell( 0, 0 ) &&
			area.Max == new NativeCell( Size - 1, Size - 1 )) ) return;
		for ( int y = area.Min.Y; y <= area.Max.Y && y < Size; y++ )
		for ( int x = area.Min.X; x <= area.Max.X && x < Size; x++ )
			_patrol[y * Size + x] = true;
	}

	// 005db715..005db744, 005de87d..005de8a6. RegionFX[4] on the placed cell.
	public void AddCamera( NativeCell cell ) => Spread( cell, 8, 25 );

	// 005d7560 / 005d7770: inclusive square, integer Manhattan falloff.
	internal void Spread( NativeCell cell, int radius, int strength )
	{
		for ( int y = Math.Max( 0, cell.Y - radius ); y <= Math.Min( Size - 1, cell.Y + radius ); y++ )
		for ( int x = Math.Max( 0, cell.X - radius ); x <= Math.Min( Size - 1, cell.X + radius ); x++ )
			_effect[y * Size + x] += (short)(strength / (1 + Math.Abs( cell.X - x ) + Math.Abs( cell.Y - y )));
	}

	// 005d7420, 00632459. This is the signed short used by the guard dispatcher.
	public short Level( NativeCell cell ) => _effect[cell.Y * Size + cell.X];

	public SecurityCoverage Measure( ReadOnlySpan<ParkAwardTile> tiles )
	{
		if ( tiles.Length != Size * Size ) throw new ArgumentException( "Expected a full park map.", nameof( tiles ) );
		int eligible = 0, patrolled = 0, covered = 0;
		// 005b8a70 mode 0 and 005b8d10 call 0067f590, 0067f660 and 0067f690.
		for ( int i = 0; i < tiles.Length; i++ )
		{
			if ( tiles[i].Type is 2 or 7 or 30 ) continue;
			eligible++;
			if ( _patrol[i] ) patrolled++;
			if ( _effect[i] > 0 ) covered++;
		}
		return new( eligible, patrolled, covered );
	}
}
