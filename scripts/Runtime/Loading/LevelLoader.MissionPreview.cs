using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	// The land each mission adds. Game.exe 005f0940 reads extent.%03d of the
	// completed mission (00678b00: 128x128 bytes, x then y, 0 opens the tile).
	// The retail install does not ship those files, so the land is rebuilt from
	// the mission's BoundaryClicks, which they follow. The debug menu can also
	// open it by hand; that never writes campaign state.
	internal const int MissionCount = 18;
	public int PreviewMission { get; private set; }
	internal event Action? PreviewChanged;
	private readonly HashSet<int> _manualExpansions = new();
	private readonly List<PreviewRegion> _previewRegions = new();
	internal int PreviewRegionCount => _previewRegions.Count;
	internal int OpenRegionCount => _previewRegions.Count( r => r.Open );
	public int OpenExpansions() => OpenRegionCount;
	internal string PreviewDetails => string.Join( ", ", _previewRegions.Where( r => r.Open ).Select( r => $"Miss{r.Number:00}" ) );

	private sealed class PreviewRegion( int number )
	{
		public readonly int Number = number;
		public bool Open;
		public readonly List<ShaderMaterial> Materials = new();
		public readonly List<Vector2I> BuildLocks = new();
		public readonly List<Vector2I> TerrainLocks = new();
	}

	public void SelectPreviewMission( int number )
	{
		if ( number < 0 || number >= MissionCount ) return;
		PreviewMission = number;
		_manualExpansions.Clear();
		RefreshMissionPreview();
	}

	private Dictionary<Vector2I, PreviewRegion> PrepareMissionPreview(
		HashSet<Vector2I> visualLocks, HashSet<Vector2I> buildLocks, HashSet<Vector2I> floor )
	{
		var regions = new Dictionary<Vector2I, PreviewRegion>();
		int theme = CurrentLevel.ToLowerInvariant() switch { "arabian" => 0, "science" => 1, "water" => 2, _ => -1 };
		if ( theme < 0 || visualLocks.Count == 0 ) return regions;

		// 005d7a70 and 00677cf0 anchor clicks at entrance B + (3,0).
		// The map stores SAM Y along tile X, as in ParseHoardings. The two more
		// rows match the extent masks of an early build (all twelve missions).
		var entrance = SamLoader.LoadLevel( $"levels/{CurrentLevel}" ).FixedItems;
		var offset = GetHoardingsMapSampleOffset( CurrentLevel );
		var origin = new Vector2I( entrance.EntranceBY + 2, entrance.EntranceBX + 3 ) - offset;
		// Include initially lit ground as a source along the perimeter. Some
		// strips only touch the starting park, separated by water on both sides.
		var candidates = visualLocks.Union( floor ).ToArray();
		for ( int i = 0; i < MissionCount; i++ )
		{
			var mission = SamLoader.LoadMission( $"missions/miss{i:00}.sam" );
			if ( mission == null || !mission.LoadNewHoardings || mission.EndingTheme != theme ||
				mission.BoundaryClicks.Count < 3 ) continue;
			int id = mission.BlockingObstacle?.Type ?? mission.ObstacleOpenedId;
			var region = new PreviewRegion( i );
			_previewRegions.Add( region );
			// Each contour includes previous expansions. Assign each locked tile
			// once so an out-of-order menu trigger opens only its own addition.
			foreach ( var cell in candidates )
			{
				if ( regions.ContainsKey( cell ) || !InsideBoundary( cell - origin, mission.BoundaryClicks ) ) continue;
				regions.Add( cell, region );
			}
			foreach ( var item in GetNode<Node>( "obstacles" ).GetChildren() )
			{
				if ( !item.HasMeta( "dbg_sam_id" ) || !TryGetMetadataInt( item, "dbg_sam_id", out int samId ) ||
					samId != id || item.GetNodeOrNull<GodotRideVM>( $"{item.Name}_rse" ) is not {} vm ) continue;
				vm.ObstaclePresentationActive += active =>
				{
					if ( active || vm.SettingUp || region.Open || !_previewRegions.Contains( region ) ) return;
					_manualExpansions.Add( region.Number );
					while ( PreviewMission + 1 < MissionCount && _manualExpansions.Remove( PreviewMission ) )
						PreviewMission++;
					RefreshMissionPreview();
				};
			}
		}
		// The final SAM contour stops short of the physical fence. Extend the
		// nearest region across unassigned base.MD2 floor only, never across
		// missing ground or through a different mission's boundary.
		var frontier = new Queue<Vector2I>( regions.Keys.Where( floor.Contains ) );
		while ( frontier.TryDequeue( out var cell ) )
		{
			Extend( cell + Vector2I.Left );
			Extend( cell + Vector2I.Right );
			Extend( cell + Vector2I.Up );
			Extend( cell + Vector2I.Down );

			void Extend( Vector2I next )
			{
				if ( regions.ContainsKey( next ) || !floor.Contains( next ) ) return;
				regions.Add( next, regions[cell] );
				frontier.Enqueue( next );
			}
		}

		// Locked water and walls have no floor tile to flood through: give what is
		// left to the region beside it, so it lights up with its bank.
		var rest = new Queue<Vector2I>( regions.Keys );
		while ( rest.TryDequeue( out var cell ) )
			foreach ( var next in new[] { cell + Vector2I.Left, cell + Vector2I.Right, cell + Vector2I.Up, cell + Vector2I.Down } )
				if ( visualLocks.Contains( next ) && regions.TryAdd( next, regions[cell] ) )
					rest.Enqueue( next );

		// Keep the initial hoardings.map authoritative, including on rewind.
		foreach ( var cell in floor )
			if ( !visualLocks.Contains( cell ) ) regions.Remove( cell );

		RejoinStrays( regions, floor );

		foreach ( var (cell, region) in regions )
		{
			if ( buildLocks.Contains( cell ) ) region.BuildLocks.Add( cell );
			if ( _parkLockManagedBrightnessTiles.Contains( cell ) ) region.TerrainLocks.Add( cell );
		}
		return regions;
	}

	// The contours are a fit (see above) and overshoot by a tile or two, leaving bits of one
	// expansion inside another: the top one then opened a strip of the lake's pocket. A patch
	// cut off from its expansion's main ground goes to the one it borders most.
	private void RejoinStrays( Dictionary<Vector2I, PreviewRegion> regions, HashSet<Vector2I> floor )
	{
		var steps = new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };
		var moves = new List<(List<Vector2I> Cells, PreviewRegion To)>();
		foreach ( var region in _previewRegions )
		{
			var left = regions.Where( pair => pair.Value == region && floor.Contains( pair.Key ) )
				.Select( pair => pair.Key ).ToHashSet();
			var patches = new List<List<Vector2I>>();
			while ( left.Count > 0 )
			{
				var patch = new List<Vector2I> { left.First() };
				left.Remove( patch[0] );
				for ( int i = 0; i < patch.Count; i++ )
					foreach ( var step in steps )
						if ( left.Remove( patch[i] + step ) )
							patch.Add( patch[i] + step );
				patches.Add( patch );
			}

			foreach ( var patch in patches.OrderByDescending( patch => patch.Count ).Skip( 1 ) )
			{
				var borders = patch.SelectMany( cell => steps.Select( step => regions.GetValueOrDefault( cell + step ) ) )
					.Where( other => other != null && other != region ).ToList();
				if ( borders.Count > 0 )
					moves.Add( (patch, borders.GroupBy( other => other! ).MaxBy( group => group.Count() )!.Key) );
			}
		}

		foreach ( var (cells, to) in moves )
			foreach ( var cell in cells )
				regions[cell] = to;
	}

	private static bool InsideBoundary( Vector2I tile, List<(int X, int Y)> points )
	{
		// All shipped boundaries are orthogonal. Cross vertical edges at
		// tile centre, counting the lower end only, including the closing edge.
		bool inside = false;
		var previous = points[^1];
		foreach ( var point in points )
		{
			if ( (point.Y > tile.X) != (previous.Y > tile.X) && point.X > tile.Y )
				inside = !inside;
			previous = point;
		}
		return inside;
	}

	internal void RefreshMissionPreview()
	{
		bool changed = false;
		int done = Math.Max( PreviewMission, ParkMissions.MissionsDone( SessionProgress ) );
		foreach ( var region in _previewRegions )
		{
			bool open = region.Number < done || _manualExpansions.Contains( region.Number );
			if ( open == region.Open ) continue;
			region.Open = open;
			changed = true;
			float light = open ? FloorTileBrightness : LockedHoardingTileBrightness;
			foreach ( var cell in region.TerrainLocks )
			{
				if ( open ) _terrainBrightnessByMapCoord.Remove( cell );
				else _terrainBrightnessByMapCoord[cell] = NormalizeFloorBrightnessFactor( light );
			}
			_terrainModule.SetPreviewLocks( region.BuildLocks, !open );
			GD.Print( $"[MissionPreview] Miss{region.Number:00} open={open} buildLocks={region.BuildLocks.Count}" );
		}
		if ( changed ) ApplyTerrainBrightnessMask( preservePose: true );
		PreviewChanged?.Invoke();
	}
}
