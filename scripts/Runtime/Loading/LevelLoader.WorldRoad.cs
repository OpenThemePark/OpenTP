using Godot;
using ModelFile = OpenTP.ModelFile;
using ModelTransformComposer = OpenTP.ModelTransformComposer;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal sealed partial class CircuitLayout
{
	// Empty faces use the constant deck height of the replacement model.
	internal readonly Dictionary<Vector2I, (float BaseY, Vector3[] Faces)> WorldRoad = [];
}

public partial class LevelLoader
{
	// World MD2 header +0xa0. Only Space has different heights for
	// wateride and the wr_trck pieces. meteor matches the latter.
	private const float JungleKartDeck = 3.1f, CryptKartDeck = 5f, SpaceKartDeck = 5f, BeeDeck = 5.005f, WaterDeck = 3.254f;
	private const float SpaceWaterStation = 4.072f, SpaceWaterDeck = 4.161f;

	// tp.exe 00451290..00451390 selects the tagged MD2 node (bit 2).
	// Project the original triangle order, including the node's parents.
	// In particular the top of Firepit is NOT its driving surface.
	private Vector3[] WorldRoadFaces( Node3D model, IGameObject def, int index, string name )
	{
		string path = ResolveVfsPath( $"{def.WadPath}/{def.WadName}.md2" );
		if ( !_fs.FileExists( path ) ) return [];
		var source = new ModelFile( new MemoryStream( _fs.ReadAllBytes( path ) ) );
		if ( index >= source.Meshes.Count || source.Meshes[index].Name != name ) return [];
		var mesh = source.Meshes[index];
		var transforms = ModelTransformComposer.ComposeMeshTransforms(
			ModelTransformComposer.NormalizeLocalTransforms( source.Meshes ),
			source.Meshes.Select( m => m.ParentIndex ).ToArray(), meshes: source.Meshes );
		var pose = model.GlobalTransform;
		var triangles = mesh.Indices.Select( i =>
		{
			var p = mesh.Vertices[i].Position;
			return pose * GameToGodot( System.Numerics.Vector3.Transform( new( p.X, p.Y, p.Z ), transforms[index] ) );
		} ).ToArray();
		if ( CurrentLevel == "jungle" ) return triangles;
		// 00451390..00451622 iterates material ranges in table order,
		// rejects back-facing triangles in XZ and honours the first hit.
		// Firepit has overlapping layers. Raw index order hits its underside.
		var ordered = new List<Vector3>( triangles.Length );
		foreach ( var group in mesh.Materials )
			for ( int i = group.a * 3; i < (group.a + group.b) * 3 && i + 2 < triangles.Length; i += 3 )
			{
				Vector3 a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
				// GameToGodot reverses native Z.
				if ( (b - a).Cross( c - a ).Y >= 0 ) continue;
				ordered.Add( a );
				ordered.Add( b );
				ordered.Add( c );
			}
		return ordered.ToArray();
	}

	private static void MarkWorldRoad( CircuitLayout route, int from, int count, float baseY, Vector3[] faces )
	{
		for ( int i = from; i < from + count; i++ )
		{
			var cell = route.Track.Sections[i].Tile;
			for ( int j = 0; j < 4; j++ )
				route.WorldRoad[new( cell.X + (j & 1), cell.Y + (j >> 1) )] = (baseY, faces);
		}
	}

	private void RegisterKartStation( Node3D station, CircuitLayout route )
	{
		bool space = CurrentLevel == "space";
		var def = _objectCatalog.GetAll().FirstOrDefault( o => o.Metadata?.Id == (space ? 3150 : 2150) );
		if ( def == null ) return;
		var faces = space ? WorldRoadFaces( station, def, 10, "s_track1" )
			: WorldRoadFaces( station, def, 8, "h_trcke1" );
		if ( faces.Length > 0 ) MarkWorldRoad( route, 0, 2, station.GlobalPosition.Y, faces );
	}

	private void RegisterWorldRoad( Node3D station, Node3D model, TrackOffer offer )
	{
		var def = offer.Definition;
		Vector3[] faces = offer.Item.TypeId switch
		{
			1500 => WorldRoadFaces( model, def, 3, "gk_brdge" ),
			1501 => WorldRoadFaces( model, def, 2, "gk_mam1" ),
			2500 => WorldRoadFaces( model, def, 6, "h_trkblade" ),
			2501 => WorldRoadFaces( model, def, 2, "hp_pitbridge" ),
			3500 => WorldRoadFaces( model, def, 6, "j_track" ),
			// beejump tags 8/9 are vertical caps. In mode 2, 00451242
			// still adds header +a0 after the first driving face is found.
			4500 => WorldRoadFaces( model, def, 10, "hexroad01a" )
				.Concat( WorldRoadFaces( model, def, 11, "bridge01" ) )
				.Concat( WorldRoadFaces( model, def, 12, "hexroad01b" ) )
				.Select( point => point + Vector3.Up * BeeDeck ).ToArray(),
			_ => []
		};
		if ( offer.Route.Track.Type == -4 && offer.Item.TypeId != 4501 && faces.Length == 0 ) return;
		if ( offer.Item.TypeId is 1501 or 2501 )
			OpenFloorUnder( model, PlacementValidator.GetPlacedShapeCells( def.Metadata!, offer.Anchor.X, offer.Anchor.Y ), station );
		MarkWorldRoad( offer.Route, offer.Item.Section, offer.Item.Length, model.GlobalPosition.Y, faces );
	}

	// 00546507..00546775 resolves the owner independently at each sample,
	// then reuses the last vehicle height if no tagged triangle is hit.
	// Use rendered section bases here. World terrain deformation at the
	// seam between two rigid models is not represented by the raw map.
	internal float WorldCircuitY( CircuitLayout route, Vector3 position, float stationY, float? previousY )
	{
		var local = ToLocal( position ) / TileGrid.TileWorldSize;
		var tile = new Vector2I( Mathf.FloorToInt( local.X ), Mathf.FloorToInt( -local.Z ) );
		float kartDeck = CurrentLevel switch
		{
			"hallow" => CryptKartDeck,
			"space" => SpaceKartDeck,
			"fantasy" => BeeDeck,
			_ => JungleKartDeck
		};
		if ( route.WorldRoad.TryGetValue( tile, out var road ) )
		{
			if ( road.Faces.Length == 0 )
				return road.BaseY + (route.Track.Type == -4 ? kartDeck : CurrentLevel == "space" ? SpaceWaterDeck : WaterDeck);
			// Continue the previous sample on a miss, including the open sides of beejump.
			return ParkBumpers.SurfaceHeight( road.Faces, position, firstHit: CurrentLevel != "jungle" )
				?? previousY ?? road.BaseY + kartDeck;
		}
		bool section = route.Heights.TryGetValue( tile, out var y );
		float basis = section ? ToGlobal( new Vector3( 0, y, 0 ) ).Y : stationY;
		if ( route.Track.Type != -5 ) return basis + kartDeck;
		if ( CurrentLevel == "space" ) return basis + (section ? SpaceWaterDeck : SpaceWaterStation);
		return basis + WaterDeck;
	}
}
