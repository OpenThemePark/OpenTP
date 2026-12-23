using System.Collections.Generic;
using OpenTP.Simulation.World;

namespace OpenTP.Simulation.Visitors;

/// <summary>
/// The queue of one attraction: its tiles from the entrance outwards and the people standing
/// on them, head first. Four people stand on a tile.
/// </summary>
public sealed class NativeRideQueue
{
	/// <summary>005e0cb0 spreads people across the middle of a tile: 'r' plus 0 to 27.</summary>
	public const int MiddleFirst = 0x72, MiddleSpread = 0x1c;

	private const int PerTile = 4;

	private IReadOnlyList<NativeCell> _tiles = [];
	private NativeCell _entrance;
	private NativeCell _path;
	private readonly List<int> _people = [];

	/// <param name="tiles">Queue tiles, the one at the entrance first.</param>
	/// <param name="entrance">The attraction tile the first queue tile opens on.</param>
	/// <param name="path">The path tile the last queue tile leads to.</param>
	public NativeRideQueue( IReadOnlyList<NativeCell> tiles, NativeCell entrance, NativeCell path )
		=> Reshape( tiles, entrance, path );

	/// <summary>The player changed the queue; the people in it keep their order.</summary>
	public void Reshape( IReadOnlyList<NativeCell> tiles, NativeCell entrance, NativeCell path )
	{
		_tiles = tiles;
		_entrance = entrance;
		_path = path;
	}

	public IReadOnlyList<NativeCell> Tiles => _tiles;

	public NativeCell Entrance => _entrance;

	public NativeCell Path => _path;

	/// <summary>005e0550: the tile where people join.</summary>
	public NativeCell Back => _tiles[^1];

	/// <summary>+0x50: queue length in tiles.</summary>
	public int Length => _tiles.Count;

	/// <summary>Person ids, head first (+0x4c and the links +0x2cc of each person).</summary>
	public IReadOnlyList<int> People => _people;

	/// <summary>005dfdd0.</summary>
	public bool HasRoom => _people.Count < Length * PerTile;

	/// <summary>005dff50.</summary>
	public void Add( int person ) => _people.Add( person );

	/// <summary>005e0100.</summary>
	public bool Remove( int person ) => _people.Remove( person );

	/// <summary>
	/// Game.exe:005e0cb0: where the person with that many people in front stands, in 16.16
	/// park units.
	/// </summary>
	public NativeVector Place( int index, uint roll )
	{
		var tile = System.Math.Min( index / PerTile, Length - 1 );
		var along = (int)(index % PerTile * 0.25f * 255f);
		var middle = MiddleFirst + (int)(roll % MiddleSpread);

		// The first three places of a tile are measured along its own direction (towards the
		// attraction), the fourth along that of the tile behind it.
		var ahead = tile == 0 ? _entrance : _tiles[tile - 1];
		var from = _tiles[tile];
		if ( along > 0x80 )
		{
			from = tile + 1 < Length ? _tiles[tile + 1] : _path;
			ahead = _tiles[tile];
		}

		var (x, y) = (ahead.X - from.X, ahead.Y - from.Y) switch
		{
			(0, -1) => (middle, along),
			(1, 0) => ((along > 0x80 ? along - 0x80 : 0xff - along), middle),
			(0, 1) => (middle, 0xff - along),
			_ => (along, middle),
		};
		return new NativeVector( (_tiles[tile].X << 8 | x) << 8, (_tiles[tile].Y << 8 | y) << 8 );
	}
}
