using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private sealed record WorldCarType( string File, float FrontAdd, float RearAdd, float Lift, Vector2? Bend );
	private sealed record WorldCar( MeshInstance3D[] Parts, float Front, float Rear, float Lift );
	private sealed record WorldTrain( WorldCar[] Cars, float[] Distances );

	// World 0042f2c9..0042f350, 00436de4..00436e28. A single car is
	// the front. Caterpillar has two different end pieces, neither seated.
	private static WorldCarType[]? WorldTrainTypes( int count, Func<string, string?> field, Func<string, float, float> number )
	{
		var types = new Dictionary<int, WorldCarType>();
		var cars = new WorldCarType[count];
		for ( int i = 0; i < count; i++ )
		{
			string role = i == 0 ? "Front" : i == count - 1 ? "Rear" : "Centre";
			int index = (int)number( $"sTrainType.ui{role}CarTypeIndex", 0 );
			if ( !types.TryGetValue( index, out var type ) )
			{
				string prefix = $"asCarTypes[{index}].";
				var mesh = field( prefix + "pcMeshFilename" )?.Trim( '"' );
				if ( string.IsNullOrEmpty( mesh ) || mesh.IndexOfAny( ['/', '\\', ':'] ) >= 0 ) return null;
				type = new WorldCarType( mesh + ".MD2", number( prefix + "fFrontDistanceAdd", 0 ),
					number( prefix + "fRearDistanceAdd", 0 ), number( prefix + "fYOffset", 0 ),
					number( prefix + "bBendCar", 0 ) == 0 ? null : new Vector2(
						number( "sCoasterType.fBendElevationLow", 0 ), number( "sCoasterType.fBendElevationHigh", 0 ) ) );
				types.Add( index, type );
			}
			cars[i] = type;
		}
		return cars;
	}

	private WorldTrain? LoadWorldTrain( string path, WorldCarType[] types, Func<string, byte[], MeshInstance3D[]> spawn )
	{
		var loaded = new Dictionary<WorldCarType, WorldCar>();
		var distances = new float[types.Length];
		var cars = new WorldCar[types.Length];
		for ( int i = 0; i < types.Length; i++ )
		{
			var type = types[i];
			if ( !loaded.TryGetValue( type, out var car ) )
			{
				string file = $"{path}/{type.File}";
				if ( !_fs.FileExists( file ) ) return Failed();
				// Replace only our private copy before ModelFile collapses hidden
				// parents. All three Caterpillar roots include a half turn.
				var bytes = (byte[])_fs.ReadAllBytes( file ).Clone();
				if ( bytes.Length < 0x98 ) return Failed();
				int root = BitConverter.ToInt32( bytes, 0x78 );
				if ( root < 0x98 || root > bytes.Length - 0x50 ) return Failed();
				// 00430192..004301bc reads the original box and original root.
				float z = BitConverter.ToSingle( bytes, root + 0x48 );
				float front = BitConverter.ToSingle( bytes, 0x94 ) - z + type.FrontAdd;
				float rear = z - BitConverter.ToSingle( bytes, 0x88 ) + type.RearAdd;
				// 0043d624..0043d6be writes the pose at the root, including the
				// rotated Y offset. Here the car node supplies that pose.
				for ( int j = 0; j < 16; j++ )
					BitConverter.TryWriteBytes( bytes.AsSpan( root + 0x10 + j * 4 ), j % 5 == 0 ? 1f : 0f );
				var parts = spawn( type.File, bytes );
				if ( parts.Length == 0 ) return Failed();
				car = new WorldCar( parts, front, rear, type.Lift );
				loaded.Add( type, car );
			}
			cars[i] = car;
			if ( i == 0 ) continue;
			// 0043cc02..0043cc08. Travelled follows the nose car's pivot.
			float gap = cars[i - 1].Rear + car.Front;
			if ( !float.IsFinite( gap ) || gap <= 0 ) return Failed();
			distances[i] = distances[i - 1] + gap;
		}
		return new WorldTrain( cars, distances );

		WorldTrain? Failed()
		{
			foreach ( var part in loaded.Values.SelectMany( c => c.Parts ) ) part.Free();
			return null;
		}
	}
}
