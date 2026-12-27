using System.Globalization;

namespace OpenTP;

/// <summary>coaster.sam selects point and edge blocks independently. All block IDs are one-based.</summary>
public sealed record CoasterRailSections( CoasterRailSections.Profile Standard, CoasterRailSections.Profile Winch )
{
	public sealed record Profile( (float X, float Y, float U)[] Points, (int Texture, int From, int To)[] Edges );

	public static CoasterRailSections Read( Func<string, string?> field )
	{
		float Number( string name, float fallback = 0 ) =>
			float.TryParse( field( name ), CultureInfo.InvariantCulture, out var value ) ? value : fallback;
		var blocks = new Dictionary<int, (float X, float Y, float U)[]>();
		Profile Section( int p, int e )
		{
			if ( !blocks.TryGetValue( p, out var points ) )
			{
				var values = new List<(float, float, float)>();
				for ( int i = 0; field( $"asCrossSectionPoints{p}[{i}].fX" ) != null; ++i )
				{
					string key = $"asCrossSectionPoints{p}[{i}]";
					values.Add( (Number( key + ".fX" ), Number( key + ".fY" ), Number( key + ".fU" )) );
				}
				blocks[p] = points = values.ToArray();
			}
			var edges = new List<(int, int, int)>();
			for ( int i = 0; field( $"asCrossSectionEdges{e}[{i}].usTexture" ) != null; ++i )
			{
				string key = $"asCrossSectionEdges{e}[{i}]";
				int from = (int)Number( key + ".usCSPoint1" ), to = (int)Number( key + ".usCSPoint2" );
				if ( (uint)from < points.Length && (uint)to < points.Length )
					edges.Add( ((int)Number( key + ".usTexture" ), from, to) );
			}
			return new( points, edges.ToArray() );
		}
		int Block( int section, string kind ) =>
			(int)Number( $"asCrossSections[{section}].usCS{kind}BlockIndex", 1 );
		int winch = (int)Number( "sCoasterType.uiWinchCrossSection" );
		int first = Block( 0, "Point" );
		// tp.exe 0042e174, 0042eb0d and 0042d13f. Escape Velocity's
		// chain has its own 10 points, independent of the regular 8.
		if ( winch > 1 && Block( winch - 1, "Point" ) != first )
			return new( Section( first, Block( 0, "Edge" ) ),
				Section( Block( winch - 1, "Point" ), Block( winch - 1, "Edge" ) ) );

		// Keep the existing water/ratchet choice for shared geometry.
		// Troughs also have slope selectors. Section zero alone would
		// cover even the horizontal stretches of Log Mill with chain.
		var standard = Section( first, 1 );
		return new( standard, field( "asCrossSectionEdges2[0].usTexture" ) == null
			? standard : Section( first, 2 ) );
	}

	// At a transition both adjacent spans need their own endpoints. Elsewhere
	// only the active block participates in clearance and mesh generation.
	public (float X, float Y, float U)[] Ring( bool before, bool after ) =>
		before == after || ReferenceEquals( Standard.Points, Winch.Points )
			? (after ? Winch.Points : Standard.Points)
			: [.. Standard.Points, .. Winch.Points];

	public int Offset( bool winch, int ringLength ) => winch ? ringLength - Winch.Points.Length : 0;
}
