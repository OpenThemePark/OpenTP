using Godot;
using System.Collections.Generic;
using System.Linq;

// After a ride is placed: draw its queue until it reaches a path, then link its exit.
public partial class ParkCursorController
{
	private Vector2I _queueRide;                      // Ride being connected (queue and exit tools).
	private readonly List<Vector2I> _exitTiles = new(); // Exit path drawn so far.
	private float? _yawBeforeExit;
	private readonly Dictionary<Vector2I, MeshInstance3D> _queueMarkers = new();
	private double _queueMarkerTicks;

	// Once the tools are closed, a red square flashes on the last tile of an unfinished
	// queue and on an exit nothing leads away from (005E4AE0, the ride's
	// m_bFlashUnconnectedExit): lit for 7 ticks, dark for 2 (00687753).
	private readonly Dictionary<ulong, bool> _rideConnected = new();

	// Game.exe: a new ride stands shut behind its wall until its queue reaches a path
	// (005E1DC0), and shuts again when that link is cut (005E1BF0).
	private void SyncRideOpenings()
	{
		foreach ( var (ride, connected) in _context.Terrain.QueuedRides() )
		{
			var id = ride.GetInstanceId();
			if ( _rideConnected.TryGetValue( id, out bool was ) && was == connected )
				continue;
			_rideConnected[id] = connected;
			// +0x12d: a ride pays its running cost from its first opening on.
			if ( connected )
				ride.SetMeta( "has_opened", true );
			// Breakdowns, condemnation and upgrades keep their own picture.
			var status = _context.Loader.GetRideStatus( ride );
			if ( !connected && status == RideStatus.Open )
				_context.Loader.SetRideStatus( ride, RideStatus.Closed );
			// StartQueue can join a path immediately. An implicit Open status
			// then misses the initial World capacity and duration assignment.
			else if ( connected && (status == RideStatus.Closed ||
				status == RideStatus.Open && _context.Loader.IsWorldPark && !ride.HasMeta( "ride_status" )) )
				_context.Loader.SetRideStatus( ride, RideStatus.Open );
		}
	}

	private void FlashUnfinishedQueues( double delta )
	{
		_queueMarkerTicks = (_queueMarkerTicks + delta * 30) % 9;
		var wanted = new HashSet<Vector2I>();
		bool connecting = _tool is TerrainCursorTool.Queue or TerrainCursorTool.ExitPath;
		foreach ( var (ride, tile) in _context.Terrain.UnfinishedQueues().Concat( _context.Terrain.UnconnectedExits() ) )
			if ( !connecting || ride != _queueRide )
				wanted.Add( tile );

		foreach ( var (tile, marker) in _queueMarkers )
			marker.Visible = wanted.Contains( tile ) && _queueMarkerTicks < 7;

		foreach ( var tile in wanted )
		{
			if ( _queueMarkers.ContainsKey( tile ) ||
				!_context.Terrain.TryGetTerrainTileWorldCenter( tile.X, tile.Y, out var centre ) )
				continue;
			var marker = new MeshInstance3D
			{
				Name = $"queue_marker_{tile.X}_{tile.Y}",
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				Mesh = GetOrCreatePreviewMesh( tile, centre ),
				Visible = false,
			};
			marker.SetMeta( "dbg_ignore_interactor", true );
			_previewRoot.AddChild( marker );
			marker.GlobalPosition = centre;
			marker.SetSurfaceOverrideMaterial( 0, _objectPreviewInvalidMaterial ); // The red selector.
			_queueMarkers[tile] = marker;
		}
	}

	/// <summary>Picks up a catalogue object for placement, as the build menu does.</summary>
	public bool BeginPlacementById( string objectId )
	{
		if ( _context.Loader.CatalogObject( objectId ) is not { } definition ||
			definition.Metadata?.IsPhotoBooth == true || !CanSelectFromCatalogue( definition ) )
			return false;
		BeginObjectPlacement( definition );
		return true;
	}

	/// <summary>The tile the next exit path stroke starts from.</summary>
	public Vector2I ExitPathEnd() => _exitTiles.Count > 0 ? _exitTiles[^1] : new Vector2I( -1, -1 );

	internal void BeginQueue( Vector2I ride, bool edit = false )
	{
		SetTool( TerrainCursorTool.Queue );
		_queueRide = ride;
		UiWindowStack.Push( LeaveRideConnection, blocksCamera: false );
		if ( edit && _context.Terrain is ParkTerrainRuntime terrain ) terrain.EditingQueue = ride;
		else if ( _context.Terrain.IsQueueConnected( ride ) )
			OnQueueConnected();
	}

	private void FinishRideConnection()
	{
		var next = _afterConnection;
		SetTool( TerrainCursorTool.Pointer );
		ResumeSeries( next );
	}

	private void LeaveRideConnection() => SetTool( TerrainCursorTool.Pointer );

	// Whatever was built stays; only the mode and the turned view are undone.
	private void EndRideConnection()
	{
		if ( _context.Terrain is ParkTerrainRuntime terrain ) terrain.EditingQueue = null;
		UiWindowStack.Remove( LeaveRideConnection );
		_exitTiles.Clear();
		if ( _yawBeforeExit is { } yaw )
			_context.ParkCamera?.TurnTo( yaw );
		_yawBeforeExit = null;
	}

	private void OnQueueConnected()
	{
		UiSoundPlayer.Play( UiSoundPlayer.UiSound.ConnectPath );
		var ride = _queueRide;
		if ( _context.Terrain.RideExit( ride ) is not { } exit || !_context.Terrain.IsNormalPath( exit ) ||
			_context.Terrain.JoinsOtherPath( new[] { exit } ) )
		{
			FinishRideConnection();
			return;
		}

		SetTool( TerrainCursorTool.ExitPath );
		_queueRide = ride;
		_exitTiles.Add( exit );
		UiWindowStack.Push( LeaveRideConnection, blocksCamera: false );

		GameOptions.EnsureLoaded();
		if ( GameOptions.ExitViewTurnDegrees == 0 || _context.ParkCamera is not { } camera ||
			!_context.Terrain.TryGetTerrainTileWorldCenter( exit.X, exit.Y, out var centre ) )
			return;
		_yawBeforeExit = camera.OrbitYaw;
		camera.TurnTo( camera.OrbitYaw + Mathf.DegToRad( GameOptions.ExitViewTurnDegrees ), centre );
	}

	/// <summary>Clicking the end of an unfinished queue picks it up again.</summary>
	private bool TryResumeQueue( Vector2I tile )
	{
		if ( _context.Terrain.UnfinishedQueueAt( tile ) is not { } ride )
			return false;
		BeginQueue( ride );
		return true;
	}

	private void ProcessQueuePreview( Vector2I hoveredTile )
	{
		if ( _context.Terrain.QueueEnd( _queueRide ) is not { } end )
		{
			SetTool( TerrainCursorTool.Pointer ); // The ride or its queue was demolished.
			return;
		}

		var stroke = BuildOrthogonalPath( end, hoveredTile, disableLPositioning: true );
		bool valid = stroke.Count < 2 || CanLayQueueStroke( stroke );
		SyncStrokePreview( stroke, length => length < 2 || CanLayQueueStroke( stroke.GetRange( 0, length ) ) );
		if ( stroke.Count > 1 && valid && _context.Terrain.PlanQueue( _queueRide, stroke ) == QueueLayResult.Connected )
			MarkTile( stroke[^1], _queueLinkMaterial );
		UpdateCursor( valid );
	}

	private void HandleQueueClick( Vector2I hoveredTile )
	{
		if ( _context.Terrain.QueueEnd( _queueRide ) is not { } end )
			return;

		var stroke = BuildOrthogonalPath( end, hoveredTile, disableLPositioning: true );
		if ( stroke.Count < 2 )
			return;

		int cells = _context.Terrain.CountQueueCells( _queueRide, stroke );
		var result = CanLayQueueStroke( stroke ) ? _context.Terrain.LayQueue( _queueRide, stroke ) : QueueLayResult.Blocked;
		if ( result != QueueLayResult.Blocked && _context.Loader.Finance is { } finance )
			finance.PayTiles( cells, finance.Tuning.Costs.QueueCell );

		switch ( result )
		{
			case QueueLayResult.Blocked:
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error );
				return;
			case QueueLayResult.Laid:
				UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayPath );
				break;
			case QueueLayResult.Connected:
				HidePreview();
				OnQueueConnected();
				break;
		}
	}

	private bool CanLayQueueStroke( List<Vector2I> stroke )
		=> _context.Terrain.PlanQueue( _queueRide, stroke ) != QueueLayResult.Blocked &&
		   CanAfford( _context.Loader.Finance is { } finance
			   ? _context.Terrain.CountQueueCells( _queueRide, stroke ) * finance.Tuning.Costs.QueueCell : 0 );

	private void ProcessExitPreview( Vector2I hoveredTile )
	{
		var stroke = BuildOrthogonalPath( _exitTiles[^1], hoveredTile, disableLPositioning: true );
		bool valid = CanLayPath( stroke );
		SyncPathPreview( stroke );
		UpdateCursor( valid );
	}

	private void HandleExitPathClick( Vector2I hoveredTile )
	{
		var stroke = BuildOrthogonalPath( _exitTiles[^1], hoveredTile, disableLPositioning: true );
		if ( !CanLayPath( stroke ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.Error );
			return;
		}

		// Drawing onto an existing path connects, as does ending up beside one.
		bool joined = stroke.Any( tile => !_exitTiles.Contains( tile ) && _context.Terrain.IsNormalPath( tile ) );
		LayPaidPath( stroke );
		_exitTiles.AddRange( stroke.Skip( 1 ) );
		HidePreview();

		if ( joined || _context.Terrain.JoinsOtherPath( _exitTiles ) )
		{
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.ConnectPath );
			FinishRideConnection();
		}
		else
			UiSoundPlayer.Play( UiSoundPlayer.UiSound.LayPath );
	}
}
