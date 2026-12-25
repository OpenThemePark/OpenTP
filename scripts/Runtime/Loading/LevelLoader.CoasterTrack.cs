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
		(float X, float Y, float U)[] Points, (int Texture, int From, int To)[] Edges, string[] Textures, int Cars, TrainRules Train );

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
		var edges = new List<(int, int, int)>();
		for ( int i = 0; Field( $"asCrossSectionEdges1[{i}].usTexture" ) != null; i++ )
			edges.Add( ((int)Number( $"asCrossSectionEdges1[{i}].usTexture", 0 ), (int)Number( $"asCrossSectionEdges1[{i}].usCSPoint1", 0 ),
				(int)Number( $"asCrossSectionEdges1[{i}].usCSPoint2", 0 )) );
		var textures = new List<string>();
		for ( int i = 0; Field( $"asTextureData[{i}].pcTextureFilename" ) is { } name; i++ )
			textures.Add( name.Trim( '"' ) );

		float min = Number( "asPylonControls[0].fMinHeight", 10 );
		return new TrackShape( min, Number( "asPylonControls[0].fMaxHeight", 100 ),
			Number( "sCoasterType.fInitialPylonLoftHeight", min ), points.ToArray(), edges.ToArray(), textures.ToArray(),
			Math.Max( 1, (int)Number( "sTrainType.uiMaxCars", 3 ) ),
			// Defaults of the game's coaster type where the file says nothing.
			new TrainRules( Number( "sCoasterType.fAccelerationPerHeight", 1.5f ), Number( "sCoasterType.fUphillAccelModifier", 1 ),
				Number( "sCoasterType.fDownhillAccelModifier", 1 ), Number( "sCoasterType.fMinSpeed", 5 ),
				Number( "sCoasterType.fMaxSpeedAtMinSetting", 80 ), Number( "sCoasterType.fMaxSpeedAtMaxSetting", 130 ) ) );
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
		foreach ( var group in shape.Edges.GroupBy( e => e.Texture ) )
		{
			var surface = new SurfaceTool();
			surface.Begin( Mesh.PrimitiveType.Triangles );
			// The file lists each face a second time backwards; the material draws both sides.
			foreach ( var (_, from, to) in group.DistinctBy( e => (Math.Min( e.From, e.To ), Math.Max( e.From, e.To )) ) )
				for ( int i = 0; i < steps; i++ )
				{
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
			meshes.Add( new MeshInstance3D
			{
				Mesh = surface.Commit(),
				MaterialOverride = new StandardMaterial3D
				{
					AlbedoTexture = texture,
					AlbedoColor = texture == null ? new Color( 0.45f, 0.3f, 0.2f ) : Colors.White,
					CullMode = BaseMaterial3D.CullModeEnum.Disabled,
				},
			} );
		}
		return meshes.ToArray();
	}
}
