using System.Collections.Generic;
using OpenTPW;

/// <summary>
/// Reads player-placed path tile positions from a TPWS save file.
///
/// TPWS binary layout (confirmed from binary analysis of science level saves):
///   [0x000] Save header + park metadata
///   [0x625] "BILZ" tag
///   [0x629] 4-byte compressed size
///   [0x641] zlib deflate stream (0x78 0x9C)
///
/// Decompressed layout:
///   [0x004]  uint32 total_object_count
///   [0x380+] Path graph section — variable length, grows with placed roads
///   [?...]   Object pool — fixed-size records ending with "LDMTEJBO"
///
/// Path graph format:
///   Groups delimited by 0x3A 0x00 separators.
///   Within groups: 0x0F XX YY (OUT) and 0x14 XX YY (IN) triplets.
///   XX and YY are direct tile coordinates in the 128×128 TileGrid.
///   Padding bytes 0x00 / 0x01 appear between entries.
///   When OUT.xy == IN.xy → isolated tile (endpoint with no graph neighbours in this entry).
///   When OUT.xy != IN.xy → directed segment; interior tiles between OUT and IN are implicit.
///   Collect all unique (X, Y) pairs from both 0x0F and 0x14 entries to get
///   the full set of placed path tile positions.
/// </summary>
public static class TpwsSaveLoader
{
	// ── Public API ─────────────────────────────────────────────────────────────

	public static TpwsSaveFile? LoadSave( string tpwsPath )
	{
		try { return new TpwsSaveFile( tpwsPath ); }
		catch { return null; }
	}

	public static TpwsGameState? LoadGameState( string tpwsPath )
	{
		return LoadSave( tpwsPath )?.GameState;
	}

	/// <summary>
	/// Load a TPWS save and return all unique path tile positions as a set of
	/// (tileX, tileY) tuples. Returns null if the file cannot be read.
	/// </summary>
	public static HashSet<(int x, int y)>? LoadPathTiles( string tpwsPath )
	{
		var save = LoadSave( tpwsPath );
		return save == null ? null : new HashSet<(int x, int y)>( save.PathTiles );
	}

	/// <summary>
	/// Load a TPWS save and apply all placed path tiles to the given TileGrid.
	/// Returns the number of tiles applied, or -1 on error.
	/// </summary>
	public static int ApplyToGrid( string tpwsPath, TileGrid grid )
	{
		var tiles = LoadPathTiles( tpwsPath );
		if ( tiles == null ) return -1;

		int count = 0;
		foreach ( var (x, y) in tiles )
		{
			// Only stamp on tiles that are buildable (empty) or already paths
			if ( grid.IsBuildable( x, y ) || grid.IsPath( x, y ) )
			{
				grid.SetRaw( x, y, 0x03 );
				count++;
			}
		}
		return count;
	}
}
