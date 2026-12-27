using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenTP.Simulation.Timing;
using OpenTP.Simulation.Visitors;
using OpenTP.Simulation.World;

/// <summary>
/// Puts <see cref="NativeVisitors"/> in the loaded park: the map, the bus and the gate feed
/// the simulation, and each visitor is drawn from its esprites.wad sheet. Native tile (x, y)
/// is grid tile (y + 4, x); positions between two park turns are interpolated.
/// </summary>
public sealed partial class ParkVisitors : Node3D, INativeVisitorPark, IParkMessageReceiver
{
	private const float TurnSeconds = 0.248f, PixelSize = 0.1f;
	// Native y is four columns below the grid's: the grid reads base.map from 0x44, not 0x48.
	private const int ColumnShift = 4;
	// 006902f0 picks a sheet by index within the generation; the original order is unverified.
	private static readonly string[][] SheetNames =
	[
		["Kids/SPR_BD", "Kids/SPR_GB", "Kids/SPR_GK", "Kids/SPR_KB"],
		["Parents/SPR_FA", "Parents/SPR_MO"],
		["Grandparents/SPR_GM", "Grandparents/SPR_GR"],
	];

	private LevelLoader _level = null!;
	private string _parkName = string.Empty;
	private readonly Dictionary<string, (int Value, int DecayDays, int[] NewBonus)> _scoreDefaults = [];
	private ParkFinance _finance = null!;
	private NativeParkMap _map = null!;
	private NativeVisitors _visitors = null!;
	private NativeArrival _arrival = null!;
	private ArrivalSettings _arrivalSettings = null!;
	// The three places of each game: Game.exe names bus, heli and mono; tp.exe lists bus,
	// seaplane and ferry in the same layout, so their places are inferred.
	private static readonly string[][] VehicleNames = { new[] { "bus" }, new[] { "heli", "seaplane" }, new[] { "mono", "ferry" } };
	private readonly GodotRideVM?[] _vehicles = new GodotRideVM?[3];
	private int _vehicle;
	// Parks without a third drop-off share the last one.
	private int _busStops;
	private int _minColumn, _minRow, _columns, _rows;
	private float _sinceTurn;
	private readonly HashSet<(int X, int Y)> _paths = [];
	private readonly Dictionary<int, Body> _bodies = [];
	private readonly Sheet?[][] _sheets = new Sheet?[3][];

	// .TPC draws the visitor as the park camera sees it, from above; .FPC at eye level, for
	// the camcorder. Both have the same frames.
	private sealed class Sheet( OpenTP.TPCFile above, OpenTP.TPCFile eyeLevel, OpenTP.ESPFile animations )
	{
		private readonly Dictionary<(bool, int), (ImageTexture Texture, int X, int Y, int Width, int Height)> _frames = [];

		public OpenTP.ESPFile.Animation Animation( int id )
			=> id < animations.Animations.Count ? animations.Animations[id] : default;

		public (ImageTexture Texture, int X, int Y, int Width, int Height) Frame( bool firstPerson, int index )
		{
			if ( !_frames.TryGetValue( (firstPerson, index), out var frame ) )
			{
				var sheet = firstPerson ? eyeLevel : above;
				var meta = sheet.Frames[index];
				var image = Image.CreateFromData( meta.Width, meta.Height, false, Image.Format.Rgba8, sheet.DecodeFrame( index ) );
				_frames[(firstPerson, index)] = frame = (ImageTexture.CreateFromImage( image ), meta.DrawOffsetX,
					meta.DrawOffsetY, meta.Width, meta.Height);
			}

			return frame;
		}
	}

	private sealed class Body( Sprite3D node, MeshInstance3D shadow, Sprite3D bubble )
	{
		public readonly Sprite3D Node = node;
		public readonly MeshInstance3D Shadow = shadow;
		public readonly Sprite3D Bubble = bubble;
		public ParkSoundEmitter? Voice;
		// Milliseconds to a frame while walking.
		public int FrameTime = 250;
		public Vector3 Heading = Vector3.Back;
		public float Phase;
		public bool Seen;
	}

	public IReadOnlyList<NativeVisitor> All => _visitors.All;

	/// <summary>
	/// 0060be00: the people the park music counts stand on open ground (0), a path (1), a
	/// queue (3, 9) or tile type 10. Riders are left out too; where the original keeps them
	/// is not traced.
	/// </summary>
	public int OnFootCount => System.Linq.Enumerable.Count( _visitors.All, visitor =>
		visitor.State != NativeVisitorState.Riding &&
		_map.TileAt( visitor.Walker.Position.X >> 16, visitor.Walker.Position.Y >> 16 ).Type is 0 or 1 or 3 or 9 or 10 );

	/// <summary>One line on who is where, for the log and the tools.</summary>
	public string Describe()
	{
		var states = new SortedDictionary<NativeVisitorState, int>();
		var tiles = new List<string>();
		foreach ( var visitor in _visitors.All )
		{
			states[visitor.State] = states.GetValueOrDefault( visitor.State ) + 1;
			if ( tiles.Count < 6 )
				tiles.Add( $"{visitor.Walker.Position.X >> 16},{visitor.Walker.Position.Y >> 16}" );
		}

		var listed = string.Join( " ", System.Linq.Enumerable.Select( states, pair => $"{pair.Key}={pair.Value}" ) );
		return $"visitors {_visitors.All.Count} score {Score} [{listed}] at {string.Join( " ", tiles )} bus {TransportPhase} " +
			$"gates closed={Closed} cash {_finance.Balance}{DescribeRides()}";
	}

	/// <summary>The visitors of a playable park, or null when its data is incomplete.</summary>
	public static ParkVisitors? Create( LevelLoader level, string parkName, ParkFinance finance )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		var mapPath = $"levels/{parkName}/terrain.wad/base.map";
		if ( SamLoader.LoadVisitorSettings( parkName ) is not { } settings || !fs.FileExists( mapPath ) ||
			 !level.TryGetParkGround( out int minColumn, out int minRow, out int columns, out int rows, out var inPark ) )
		{
			GD.PushWarning( $"[Visitors] '{parkName}': no visitors, park data is incomplete" );
			return null;
		}

		var park = new ParkVisitors
		{
			Name = "visitors", _level = level, _parkName = parkName, _finance = finance, _arrivalSettings = settings.Arrival,
			_minColumn = minColumn, _minRow = minRow, _columns = columns, _rows = rows,
		};
		park._map = new NativeParkMap( fs.ReadAllBytes( mapPath ),
			( x, y ) => inPark( y + ColumnShift, x ) );
		if ( !park.LoadSheets() )
		{
			GD.PushWarning( $"[Visitors] '{parkName}': no visitor sprites" );
			park.Free();
			return null;
		}

		park.LoadThoughts();
		park._visitors = new NativeVisitors( park._map, settings.Visitors, settings.Layout,
			System.Array.ConvertAll( park._sheets, sheets => sheets.Length ), park,
			new OpenTP.Simulation.Staff.ParkMapRandom( unchecked((uint)System.DateTime.Now.Ticks) ) );
		park._busStops = settings.Layout.BusStops.Count;
		park._arrival = new NativeArrival( settings.Arrival, (uint)level.Calendar.Turn );
		level.AddChild( park );
		level.Calendar.Messages.Register( park );
		park.TakeOverTransports();
		return park;
	}

	public bool Closed => _level.EntranceGate is not { } gate || gate.GetVar( "VAR_COMMAND" ) != 1;

	public bool GatesOpen => _level.EntranceGate is { } gate && gate.GetVar( "VAR_STATUS" ) == 1;

	public int AdmissionFee => _finance.Account.AdmissionFee;

	public int Score => NativeParkScore.Compute( _level.ScoredAttractions( ScoreDefaults ) );

	private (int Value, int DecayDays, int[] NewBonus) ScoreDefaults( string category )
	{
		if ( !_scoreDefaults.TryGetValue( category, out var defaults ) )
			_scoreDefaults[category] = defaults = SamLoader.LoadScoreDefaults( _parkName, category );
		return defaults;
	}

	// Variable 1 of a transport script is its phase; after 6 the vehicle is gone.
	public int TransportPhase
	{
		get
		{
			if ( _vehicle == 0 || _vehicles[_vehicle - 1] is not { } script )
				return -1;
			var phase = script.GetVar( 1 );
			if ( phase != 6 )
				return phase;
			script.SendAway();
			_vehicle = 0;
			return -1;
		}
	}

	// 00650530.
	public bool OtherTransportRunning => _vehicle > 1;

	public void CollectAdmission() => _finance.Account.CollectAdmission();

	public IReadOnlyList<NativeCell> Bins => _bins;

	public void CollectSale( int price, int costOfGoods )
	{
		_finance.AddIncome( price );
		if ( costOfGoods > 0 )
			_finance.Withdraw( costOfGoods );
		Sales += price;
	}

	public void PayPrize( int amount ) => _finance.Withdraw( amount );

	/// <summary>One park turn.</summary>
	public void Turn( ulong turn )
	{
		SyncPaths();
		if ( _vehicles.Any( vehicle => vehicle != null ) )
			_arrival.Tick( (uint)turn, TransportPhase, _visitors.SomeoneWaitsForTransport,
				() => NativeArrival.Count( _arrivalSettings, Score, 100, _visitors.All.Count ),
				// A vehicle drops its load at its own stop: A, B or C.
				() => _visitors.Spawn( System.Math.Min( _vehicle, _busStops ) - 1 ), CallVehicle );
		SyncRides();
		SyncStaff();
		AgeRides( (uint)turn );
		RunResearch( (uint)turn );
		_visitors.Tick( (uint)turn );
		_sinceTurn = 0;
		SyncLitter();
		MurmurCrowd();

		foreach ( var body in _bodies.Values )
			body.Seen = false;
		foreach ( var visitor in _visitors.All )
			Advance( visitor );
		var gone = new List<int>();
		foreach ( var (id, body) in _bodies )
			if ( !body.Seen )
			{
				body.Node.QueueFree();
				body.Voice?.QueueFree();
				gone.Add( id );
			}

		foreach ( var id in gone )
			_bodies.Remove( id );
	}

	// The vehicles stay away until the arrival calls one, as in the game, which builds
	// them on demand. The animation test keeps them running on their own instead.
	private void TakeOverTransports()
	{
		var pending = new Stack<Node>();
		pending.Push( _level );
		while ( pending.Count > 0 )
		{
			var node = pending.Pop();
			if ( node is GodotRideVM vm )
			{
				var kind = System.Array.FindIndex( VehicleNames, names => names.Any(
					name => vm.Name.ToString().Equals( $"{name}_rse", System.StringComparison.OrdinalIgnoreCase ) ) );
				if ( kind >= 0 )
					_vehicles[kind] = vm;
			}

			foreach ( var child in node.GetChildren() )
				pending.Push( child );
		}

		if ( _vehicles.All( vehicle => vehicle == null ) )
			GD.PushWarning( "[Visitors] No transport in this park: nobody arrives" );
		if ( _level.TransportAnimationTest )
			return;
		foreach ( var vehicle in _vehicles )
			vehicle?.SendAway();
	}

	// 0064fb90: one vehicle at a time. A missing one is replaced by the monorail,
	// the helicopter or the bus, in that order.
	private void CallVehicle( int kind )
	{
		if ( _vehicle != 0 )
		{
			_vehicles[_vehicle - 1]?.SetVar( 0, 1 );
			return;
		}

		if ( kind == 0 )
			kind = 1 + (int)(GD.Randi() % 3);
		foreach ( var next in new[] { kind, 3, 2, 1 } )
		{
			if ( _vehicles[next - 1] is not { } vehicle )
				continue;
			_vehicle = next;
			vehicle.Call();
			return;
		}
	}

	private void SyncPaths()
	{
		for ( int x = _minRow; x < _minRow + _rows; x++ )
		for ( int column = _minColumn; column < _minColumn + _columns; column++ )
		{
			var tile = (x, column - ColumnShift);
			var laid = _level.IsVisitorPath( column, x );
			if ( laid == _paths.Contains( tile ) )
				continue;
			if ( laid )
				_paths.Add( tile );
			else
				_paths.Remove( tile );
			_map.SetPath( tile.x, tile.Item2, laid );
		}
	}

	private bool LoadSheets()
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		for ( int generation = 0; generation < SheetNames.Length; generation++ )
		{
			var sheets = new List<Sheet>();
			foreach ( var name in SheetNames[generation] )
			{
				var path = $"esprites.wad/Generic/{name}";
				if ( !fs.FileExists( $"{path}.tpc" ) || !fs.FileExists( $"{path}.esp" ) )
					continue;
				var above = new OpenTP.TPCFile( new System.IO.MemoryStream( fs.ReadAllBytes( $"{path}.tpc" ) ) );
				var eyeLevel = fs.FileExists( $"{path}.fpc" )
					? new OpenTP.TPCFile( new System.IO.MemoryStream( fs.ReadAllBytes( $"{path}.fpc" ) ) ) : above;
				sheets.Add( new Sheet( above, eyeLevel,
					new OpenTP.ESPFile( new System.IO.MemoryStream( fs.ReadAllBytes( $"{path}.esp" ) ) ) ) );
			}

			if ( sheets.Count == 0 )
				return false;
			_sheets[generation] = sheets.ToArray();
		}

		return true;
	}

	private void Advance( NativeVisitor visitor )
	{
		if ( !_bodies.TryGetValue( visitor.Id, out var body ) )
		{
			Sprite3D Sprite( string name ) => new()
			{
				Name = name,
				Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
				TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
				AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
				Shaded = false,
				Centered = false,
				PixelSize = PixelSize,
			};
			body = new Body( Sprite( $"visitor_{visitor.Id}" ), ParkLighting.CreateBlobShadow(), Sprite( "thought" ) );
			body.Node.AddChild( body.Shadow );
			body.Bubble.Visible = false;
			body.Node.AddChild( body.Bubble );
			AddChild( body.Node );
			_bodies.Add( visitor.Id, body );
		}

		body.Seen = true;
		if ( visitor.State != NativeVisitorState.Riding )
			body.Node.Visible = true;
		var moved = World( visitor.Walker.Position ) - World( visitor.PreviousPosition );
		if ( moved.LengthSquared() > 1e-6f )
			body.Heading = moved;
		var distance = moved.Length() / TileGrid.TileWorldSize * 65536f;
		body.FrameTime = NativeAnimation.FrameMilliseconds( distance, visitor.Running );
	}

	public override void _Process( double delta )
	{
		if ( _visitors == null || GetViewport().GetCamera3D() is not { } camera )
			return;
		_sinceTurn += (float)delta;
		var alpha = Mathf.Clamp( _sinceTurn / TurnSeconds, 0, 1 );
		var firstPerson = camera is CamcorderCamera;

		foreach ( var visitor in _visitors.All )
		{
			if ( !_bodies.TryGetValue( visitor.Id, out var body ) )
				continue;
			// A rider is up on the ride, away from the ground.
			body.Shadow.Visible = visitor.State != NativeVisitorState.Riding;
			if ( visitor.State == NativeVisitorState.Riding )
			{
				DrawRider( visitor, body, camera, firstPerson );
				body.Bubble.Visible = false;
				continue;
			}

			var position = World( visitor.PreviousPosition ).Lerp( World( visitor.Walker.Position ), alpha );
			var global = _level.GlobalTransform * position;
			if ( _level.TryGetTerrainHeightAtWorldXZ( global.X, global.Z, out var height ) )
				global.Y = height;
			var walking = visitor.PreviousPosition != visitor.Walker.Position;
			var animation = walking ? visitor.Running ? 2 : 1 : 0;
			// The sprite keeps its own time between turns; a park that stands still stops it.
			if ( walking && _sinceTurn < TurnSeconds * 1.5f )
				body.Phase += (float)delta * 1000 / System.Math.Max( 1, body.FrameTime );
			Show( visitor, body, camera, firstPerson, global, animation, walking ? (int)body.Phase : 0 );
			DrawThought( visitor, body, firstPerson );
		}

		MoveStaff( alpha );
	}

	private bool Show( NativeVisitor visitor, Body body, Camera3D camera, bool firstPerson, Vector3 global,
		int animationId, int step )
	{
		body.Node.GlobalPosition = global;

		// Directions run from the back view (0) over the right profile (2) to the front (4).
		var forward = -camera.GlobalBasis.Z;
		forward.Y = 0;
		forward = forward.LengthSquared() > 1e-6f ? forward.Normalized() : -camera.GlobalBasis.Y.Normalized();
		var angle = Mathf.Atan2( body.Heading.Dot( camera.GlobalBasis.X ), body.Heading.Dot( forward ) );
		var sector = Mathf.RoundToInt( angle / (Mathf.Pi / 4) );
		var sheets = _sheets[visitor.Generation];
		var sheet = sheets[visitor.SpriteVariant % sheets.Length]!;
		var animation = sheet.Animation( animationId );
		// Only kids have a run.
		if ( animation.FramesPerDirection == 0 )
			animation = sheet.Animation( animationId == 2 ? 1 : 0 );
		var direction = System.Math.Min( System.Math.Abs( sector ), System.Math.Max( 1, animation.Directions ) - 1 );
		var frame = sheet.Frame( firstPerson,
			animation.FirstFrame + direction * animation.FramesPerDirection + step % animation.FramesPerDirection );
		var mirrored = sector < 0 && sector > -4;
		body.Node.Texture = frame.Texture;
		body.Node.FlipH = mirrored;
		body.Node.Offset = new Vector2( mirrored ? -(frame.X + frame.Width) : frame.X, -(frame.Y + frame.Height) );
		return true;
	}

	private Vector3 World( NativeVector position )
		=> new( (position.X / 65536f - _minRow) * TileGrid.TileWorldSize, 0,
			-(position.Y / 65536f + ColumnShift - _minColumn) * TileGrid.TileWorldSize );
}
