using Godot;
using System.Collections.Generic;
using System.Linq;

public sealed partial class ParkTerrainRuntime
{
	// tp.exe 005356a6..ad, 00535d21..2f. An ordinary path can be replaced
	// by a wall. Queues and paths flagged 0x20 cannot. Keep the known
	// protected owners and links until the full native mask is available.
	internal bool CanReserveTrackWalls( IReadOnlyList<Vector2I> cells )
	{
		if ( !CanReserve( cells ) ) return false;
		foreach ( var t in cells )
		{
			if ( _obstaclePaths.Contains( t ) ) return false;
			if ( !IsNormalPath( t ) ) continue;
			if ( _queuesByRide.Values.Any( chain => chain.Path == t || chain.Exit == t ) ||
				_placedObjectsByAnchor.Values.Any( p => p.BuildingLinks.Any( link => link.Coord == t ) ) ||
				_pathTileStatesByMapCoord.ContainsKey( t ) ) return false;
		}
		return true;
	}
}
