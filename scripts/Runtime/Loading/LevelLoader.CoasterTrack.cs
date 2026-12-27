using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>
/// The track as coaster.sam describes it: pylon heights between fMinHeight and fMaxHeight
/// (Game.exe:00473bf0) and a cross-section swept along the rail.
/// </summary>
public partial class LevelLoader
{
	private sealed record TrackShape( float MinHeight, float MaxHeight, float InitialHeight,
		OpenTP.CoasterRailSections Rails, string[] Textures, int Cars, TrainRules Train, float[] Scroll,
		float BankDivisor, bool Banks, float WinchSpeed, bool Trough, float Friction, string? CarMesh, float InclineMultiplier, float BankMultiplier,
		string? PylonMesh, string? LoopMesh, float? SuspendedCarOffset, WorldCarType[]? WorldCars );

	private TrackShape ShapeOfTrack( int objectId )
	{
		var ride = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == objectId );
		var text = ride != null && _fs.FileExists( $"{ride.WadPath}/coaster.sam" )
			? System.Text.Encoding.Latin1.GetString( _fs.ReadAllBytes( $"{ride.WadPath}/coaster.sam" ) )
			: "";
		string? Field( string key )
			=> Regex.Match( text, $@"(?m)^{Regex.Escape( key )}[ \t]+([^ \t\r\n]+)" ) is { Success: true } match
				? match.Groups[1].Value
				: null;
		float Number( string key, float otherwise )
			=> Field( key ) is { } value && float.TryParse( value, CultureInfo.InvariantCulture, out var number ) ? number : otherwise;
		float Override( string key, float original )
		{
			float value = Number( key, 0 );
			return value == 0 ? original : value;
		}

		int frontCar = (int)Number( "sTrainType.uiFrontCarTypeIndex", 0 );
		int count = Math.Max( 1, (int)Number( "sTrainType.uiMaxCars", 3 ) );
		var rails = OpenTP.CoasterRailSections.Read( Field );
		var textures = new List<string>();
		var scroll = new List<float>();
		for ( int i = 0; Field( $"asTextureData[{i}].pcTextureFilename" ) is { } name; i++ )
		{
			textures.Add( name.Trim( '"' ) );
			scroll.Add( Number( $"asTextureData[{i}].fScrollRate", 0 ) );
		}

		float min = Number( "asPylonControls[0].fMinHeight", 10 );
		return new TrackShape( min, Number( "asPylonControls[0].fMaxHeight", 100 ),
			Number( "sCoasterType.fInitialPylonLoftHeight", min ), rails, textures.ToArray(),
			count,
			// Defaults of the game's coaster type where the file says nothing.
			new TrainRules( Number( "sCoasterType.fAccelerationPerHeight", 1.5f ), Number( "sCoasterType.fUphillAccelModifier", 1 ),
				Number( "sCoasterType.fDownhillAccelModifier", 1 ), Number( "sCoasterType.fMinSpeed", 5 ),
				Number( "sCoasterType.fMaxSpeedAtMinSetting", 80 ), Number( "sCoasterType.fMaxSpeedAtMaxSetting", 130 ) ),
			scroll.ToArray(), Number( "sCoasterType.fAutoBankDivisor", 4 ),
			Number( "sCoasterType.bNoAutoBanking", 0 ) == 0,
			// 0046dfe4 and 0046dff8. Zero-valued numeric overrides are ignored in 0046d1d0.
			Override( "sCoasterType.fWinchSpeed", 5 ),
			Number( "sCoasterType.bSpecialIsTrough", 0 ) != 0,
			Override( "sCoasterType.fFrictionMultiplier", .8f ),
			Field( $"asCarTypes[{frontCar}].pcMeshFilename" )?.Trim( '"' ),
			Number( "asPylonControls[0].fInclineAnimMultiplier", 0 ),
			Number( "asPylonControls[0].fBankAnimMultiplier", 0 ),
			Field( "asPylonControls[0].pcMeshFilename" )?.Trim( '"' ),
			Field( "asPylonControls[1].pcMeshFilename" )?.Trim( '"' ),
			Number( "sCoasterType.bIsSuspendedCoaster", 0 ) != 0
				? Number( $"asCarTypes[{frontCar}].fYOffset", 0 ) : null,
			IsWorldPark ? WorldTrainTypes( count, Field, Number ) : null );
	}

	// The editor stores a level, not a normalized .cos loft. Apply the pylon
	// limits after resolving that request, leaving higher saved levels intact.
	private static float LevelHeight( TrackShape shape, int level )
		=> OpenTP.Simulation.Visitors.CoasterHeight.Pylon(
			shape.InitialHeight + level * (shape.MaxHeight - shape.InitialHeight) / 3,
			shape.MinHeight, shape.MaxHeight );

	// Same loader-local corners as QueueFloorTile, including the seam with base.MD2.
	internal Vector3 CoasterGuideCorner( Vector2I grid )
	{
		var point = OpenTP.Simulation.World.ParkMapTransform.TileOrigin(
			grid.X, grid.Y, _bbMinTx, _bbMinTy, TileGrid.TileWorldSize );
		int col = grid.Y - _bbMinTy, row = grid.X - _bbMinTx;
		float y = _terrainHeightField is { } field && (uint)col < field.CornerWidth && (uint)row < field.CornerDepth
			? field.GetCornerHeight( col, row ) : 0;
		return new Vector3( point.X, SeamHeight( point.X, point.Z, y + FloorTerrainClearanceY ) + 0.35f, point.Z );
	}

	public float TrackHeight( int objectId, int level ) => LevelHeight( ShapeOfTrack( objectId ), level );

	// A design states each pylon's loft; braces stacked on one pylon add up, lowest first.
	private static float[] PylonHeights( TrackShape shape, IReadOnlyList<OpenTP.CosPylon> pylons, CoasterModels? models )
	{
		float Own( OpenTP.CosPylon p ) => float.IsNaN( p.ValueE8 )
			? LevelHeight( shape, p.Kind )
			: models?.Motion( p )?.Height( p.ValueE8 ) ?? Mathf.Lerp( shape.MinHeight, shape.MaxHeight, p.ValueE8 );
		// 00471aca..00471b03. A real higher floor uses the animated
		// 0x100000 marker of the floor below. Keep the 0046f513 estimate
		// for old or incomplete records without a bound model.
		float RootOfNext( OpenTP.CosPylon p )
			=> models?.Motion( p ) is { CanStack: true } motion && float.IsFinite( p.ValueE8 )
				? motion.StackHeight( p.ValueE8 ) : Own( p ) + (models?.Motion( p )?.StackGap ?? 0);
		return pylons.Select( p => float.IsNaN( p.ValueE8 )
			? Own( p )
			: Own( p ) + pylons.Where( q => q.Cell.X == p.Cell.X && q.Cell.Y == p.Cell.Y && q.Kind < p.Kind )
				.OrderBy( q => q.Kind ).Sum( RootOfNext ) ).ToArray();
	}

	private static Vector3[][] RailSections( TrackShape shape, Curve3D curve, Vector3[] ups )
	{
		float length = curve.GetBakedLength();
		int steps = ups.Length - 1;
		var rings = new Vector3[steps + 1][];
		var lift = ReferenceEquals( shape.Rails.Standard.Points, shape.Rails.Winch.Points ) ? null : LiftAlong( shape, curve );
		bool Raised( int span ) => lift != null && lift[span * lift.Length / steps];
		for ( int i = 0; i <= steps; i++ )
		{
			float at = length * i / steps;
			var position = curve.SampleBaked( at, true );
			var forward = (curve.SampleBaked( Mathf.Min( at + 0.5f, length ), true ) -
				curve.SampleBaked( Mathf.Max( at - 0.5f, 0 ), true )).Normalized();
			var basis = Facing( forward, ups[i] );
			var points = shape.Rails.Ring( Raised( Math.Max( i - 1, 0 ) ), Raised( Math.Min( i, steps - 1 ) ) );
			rings[i] = points.Select( p => position + basis.X * p.X + basis.Y * p.Y ).ToArray();
		}

		return rings;
	}

	private static MeshInstance3D[] Sweep( TrackShape shape, Curve3D curve, Vector3[][] rings,
		Dictionary<string, ImageTexture> textures )
	{
		var lift = LiftAlong( shape, curve );
		float length = curve.GetBakedLength();
		int steps = rings.Length - 1;
		var meshes = new List<MeshInstance3D>();
		var lifted = shape.Rails.Winch.Edges;
		var sets = shape.Rails.Standard.Edges.GroupBy( e => e.Texture ).Select( g => (Group: g, Lift: false) )
			.Concat( lifted.GroupBy( e => e.Texture ).Select( g => (Group: g, Lift: true) ) );
		foreach ( var (group, onLift) in sets )
		{
			if ( !Enumerable.Range( 0, steps ).Any( i => lift[i * lift.Length / steps] == onLift ) )
				continue;
			var profile = onLift ? shape.Rails.Winch : shape.Rails.Standard;
			var surface = new SurfaceTool();
			surface.Begin( Mesh.PrimitiveType.Triangles );
			// The file lists each face a second time backwards; the material draws both sides.
			foreach ( var (_, from, to) in group.DistinctBy( e => (Math.Min( e.From, e.To ), Math.Max( e.From, e.To )) ) )
				for ( int i = 0; i < steps; i++ )
				{
					if ( lift[i * lift.Length / steps] != onLift )
						continue;
					(Vector3 At, Vector2 Uv) Corner( int ring, int point )
						=> (rings[ring][shape.Rails.Offset( onLift, rings[ring].Length ) + point], new Vector2( profile.Points[point].U, length * ring / steps / 10 ));
					foreach ( var corner in new[] { Corner( i, from ), Corner( i, to ), Corner( i + 1, to ),
						Corner( i, from ), Corner( i + 1, to ), Corner( i + 1, from ) } )
					{
						surface.SetUV( corner.Uv );
						surface.AddVertex( corner.At );
					}
				}
			surface.GenerateNormals();

			var name = group.Key < shape.Textures.Length ? shape.Textures[group.Key] : "";
			var texture = textures.GetValueOrDefault( name ) ??
				textures.GetValueOrDefault( System.IO.Path.GetFileNameWithoutExtension( name ) );
			var material = new StandardMaterial3D
			{
				AlbedoTexture = texture,
				AlbedoColor = texture == null ? new Color( 0.45f, 0.3f, 0.2f ) : Colors.White,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled,
			};
			var part = new MeshInstance3D { Mesh = surface.Commit(), MaterialOverride = material };
			// The chain runs: fScrollRate of its texture.
			if ( group.Key < shape.Scroll.Length && shape.Scroll[group.Key] != 0 )
				part.AddChild( new ScrollingTexture( material, shape.Scroll[group.Key] ) );
			meshes.Add( part );
		}
		return meshes.ToArray();
	}

	// CalculateTrackGForcesSpeedAndExcitement: the speed is carried round from the station, and
	// wherever it falls to the floor a lift pulls the train.
	private static bool[] LiftAlong( TrackShape shape, Curve3D curve )
	{
		float length = curve.GetBakedLength();
		var lift = new bool[Mathf.Max( 2, Mathf.CeilToInt( length / 4 ) )];
		var rules = shape.Train;
		float speed = rules.MinSpeed, height = curve.SampleBaked( 0 ).Y;
		for ( int i = 0; i < lift.Length; i++ )
		{
			float next = curve.SampleBaked( length * (i + 1) / lift.Length ).Y;
			float drop = height - next;
			speed += rules.PerHeight * drop * (drop < 0 ? rules.Uphill : rules.Downhill);
			// Only a climb at the floor speed needs the chain.
			lift[i] = speed <= rules.MinSpeed && drop < -0.1f;
			speed = Mathf.Clamp( speed, rules.MinSpeed, Mathf.Max( rules.MinSpeed, rules.MaxSpeedAtMaxSetting ) );
			height = next;
		}
		return lift;
	}

	// GetBankAtBrace: the turn at a pylon, times the speed there, over the divisor and the two
	// gaps beside it. Designs carry their own banking.
	private static float[] AutoBanks( TrackShape shape, IReadOnlyList<OpenTP.CosPylon> pylons, Vector3[] tops,
		Vector3 east, Vector3 south, bool closed )
	{
		var banks = new float[tops.Length];
		var rules = shape.Train;
		float speed = rules.MinSpeed;
		for ( int i = 0; i < tops.Length; i++ )
		{
			// 00490842 and 004897ea store the loop control in +f8, with zero bank.
			banks[i] = LoopOf( pylons[i].Flags ) == 0 ? pylons[i].ValueD8 : 0;
			bool ends = !closed && (i == 0 || i == tops.Length - 1);
			var before = tops[Mathf.PosMod( i - 1, tops.Length )];
			var after = tops[(i + 1) % tops.Length];
			if ( shape.Banks && !ends && float.IsNaN( pylons[i].ValueE0 ) && LoopOf( pylons[i].Flags ) == 0 )
			{
				var (into, onward) = (tops[i] - before, after - tops[i]);
				var a = new Vector2( into.Dot( east ), into.Dot( south ) );
				var b = new Vector2( onward.Dot( east ), onward.Dot( south ) );
				banks[i] = a.AngleTo( b ) * speed / shape.BankDivisor / Mathf.Max( 1, tops[i].DistanceTo( before ) + tops[i].DistanceTo( after ) );
			}
			float drop = tops[i].Y - after.Y;
			speed = Mathf.Max( rules.MinSpeed, speed + rules.PerHeight * drop * (drop < 0 ? rules.Uphill : rules.Downhill) );
		}
		return banks;
	}
}
