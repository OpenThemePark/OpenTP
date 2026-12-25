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
		(float X, float Y, float U)[] Points, (int Texture, int From, int To)[] Edges, string[] Textures, int Cars, TrainRules Train, (int Texture, int From, int To)[] LiftEdges, float[] Scroll,
		float BankDivisor, bool Banks );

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

		var points = new List<(float, float, float)>();
		for ( int i = 0; Field( $"asCrossSectionPoints1[{i}].fX" ) != null; i++ )
			points.Add( (Number( $"asCrossSectionPoints1[{i}].fX", 0 ), Number( $"asCrossSectionPoints1[{i}].fY", 0 ),
				Number( $"asCrossSectionPoints1[{i}].fU", 0 )) );
		(int, int, int)[] Edges( int set )
		{
			var list = new List<(int, int, int)>();
			for ( int i = 0; Field( $"asCrossSectionEdges{set}[{i}].usTexture" ) != null; i++ )
				list.Add( ((int)Number( $"asCrossSectionEdges{set}[{i}].usTexture", 0 ),
					(int)Number( $"asCrossSectionEdges{set}[{i}].usCSPoint1", 0 ), (int)Number( $"asCrossSectionEdges{set}[{i}].usCSPoint2", 0 )) );
			return list.ToArray();
		}
		var textures = new List<string>();
		var scroll = new List<float>();
		for ( int i = 0; Field( $"asTextureData[{i}].pcTextureFilename" ) is { } name; i++ )
		{
			textures.Add( name.Trim( '"' ) );
			scroll.Add( Number( $"asTextureData[{i}].fScrollRate", 0 ) );
		}

		float min = Number( "asPylonControls[0].fMinHeight", 10 );
		return new TrackShape( min, Number( "asPylonControls[0].fMaxHeight", 100 ),
			Number( "sCoasterType.fInitialPylonLoftHeight", min ), points.ToArray(), Edges( 1 ), textures.ToArray(),
			Math.Max( 1, (int)Number( "sTrainType.uiMaxCars", 3 ) ),
			// Defaults of the game's coaster type where the file says nothing.
			new TrainRules( Number( "sCoasterType.fAccelerationPerHeight", 1.5f ), Number( "sCoasterType.fUphillAccelModifier", 1 ),
				Number( "sCoasterType.fDownhillAccelModifier", 1 ), Number( "sCoasterType.fMinSpeed", 5 ),
				Number( "sCoasterType.fMaxSpeedAtMinSetting", 80 ), Number( "sCoasterType.fMaxSpeedAtMaxSetting", 130 ) ),
			Edges( 2 ), scroll.ToArray(), Number( "sCoasterType.fAutoBankDivisor", 4 ),
			Number( "sCoasterType.bNoAutoBanking", 0 ) == 0 );
	}

	// A hand-built level: the height a new pylon starts at, then thirds up to the highest.
	private static float LevelHeight( TrackShape shape, int level )
		=> shape.InitialHeight + level * (shape.MaxHeight - shape.InitialHeight) / 3;

	public float TrackHeight( int objectId, int level ) => LevelHeight( ShapeOfTrack( objectId ), level );

	// A design states each pylon's loft; braces stacked on one pylon add up, lowest first.
	private static float[] PylonHeights( TrackShape shape, IReadOnlyList<OpenTP.CosPylon> pylons )
	{
		float Own( OpenTP.CosPylon p ) => float.IsNaN( p.ValueE8 )
			? LevelHeight( shape, p.Kind )
			: Mathf.Lerp( shape.MinHeight, shape.MaxHeight, p.ValueE8 );
		return pylons.Select( p => float.IsNaN( p.ValueE8 )
			? Own( p )
			: Own( p ) + pylons.Where( q => q.Cell.X == p.Cell.X && q.Cell.Y == p.Cell.Y && q.Kind < p.Kind ).Sum( Own ) ).ToArray();
	}

	private static MeshInstance3D[] Sweep( TrackShape shape, Curve3D curve, Func<float, Vector3> up,
		Dictionary<string, ImageTexture> textures )
	{
		var lift = LiftAlong( shape, curve );
		float length = curve.GetBakedLength();
		int steps = Mathf.Max( 2, Mathf.CeilToInt( length / 1.5f ) );
		var rings = new Vector3[steps + 1][];
		for ( int i = 0; i <= steps; i++ )
		{
			float at = length * i / steps;
			var position = curve.SampleBaked( at, true );
			var forward = (curve.SampleBaked( Mathf.Min( at + 0.5f, length ), true ) -
				curve.SampleBaked( Mathf.Max( at - 0.5f, 0 ), true )).Normalized();
			var basis = Facing( forward, up( at ) );
			rings[i] = shape.Points.Select( p => position + basis.X * p.X + basis.Y * p.Y ).ToArray();
		}

		var meshes = new List<MeshInstance3D>();
		var lifted = shape.LiftEdges.Length > 0 ? shape.LiftEdges : shape.Edges;
		var sets = shape.Edges.GroupBy( e => e.Texture ).Select( g => (Group: g, Lift: false) )
			.Concat( lifted.GroupBy( e => e.Texture ).Select( g => (Group: g, Lift: true) ) );
		foreach ( var (group, onLift) in sets )
		{
			if ( !Enumerable.Range( 0, steps ).Any( i => lift[i * lift.Length / steps] == onLift ) )
				continue;
			var surface = new SurfaceTool();
			surface.Begin( Mesh.PrimitiveType.Triangles );
			// The file lists each face a second time backwards; the material draws both sides.
			foreach ( var (_, from, to) in group.DistinctBy( e => (Math.Min( e.From, e.To ), Math.Max( e.From, e.To )) ) )
				for ( int i = 0; i < steps; i++ )
				{
					if ( lift[i * lift.Length / steps] != onLift )
						continue;
					(Vector3 At, Vector2 Uv) Corner( int ring, int point )
						=> (rings[ring][point], new Vector2( shape.Points[point].U, length * ring / steps / 10 ));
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
			banks[i] = pylons[i].ValueD8;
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
