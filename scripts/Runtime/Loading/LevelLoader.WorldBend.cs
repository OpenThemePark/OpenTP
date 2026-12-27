using Godot;
using System;
using N = System.Numerics;

public partial class LevelLoader
{
	private sealed record WorldBendModel( SurfaceAnimationBuffer[] Surfaces, N.Matrix4x4[] Transforms, Vector2 Heights );

	// World 0043d730 calls 00438800 on the moving, waiting and restored
	// train. Both World vehicles with bBendCar use a single mesh and car.
	private Action<float, Vector3> BindWorldBend( Curve3D curve, MeshInstance3D shell, WorldBendModel model )
	{
		// 004369b7 and 0043c512..0043c542. Keep the samples immutable so
		// the chord seen from the pivot has the same fraction at both ends.
		const float step = 3;
		float length = curve.GetBakedLength();
		int count = Mathf.CeilToInt( length / step );
		var path = new Vector3[count + 1];
		var lift = new float[count + 1];
		var yawAt = new float[count + 1];
		for ( int i = 0; i <= count; i++ )
			path[i] = curve.SampleBaked( Mathf.Min( length, step * i ), true );
		for ( int i = 0; i <= count; i++ )
		{
			var delta = path[Math.Min( count, i + 1 )] - path[i];
			lift[i] = i > 0 && delta.Normalized().Y > .01745f ? model.Heights.Y : model.Heights.X;
			yawAt[i] = Mathf.Atan2( delta.X, -delta.Z );
		}

		// Keep the source vertex in the node's own frame. CrocCar and
		// Maggot both have a translated child below the animated root.
		float min = 0, max = 0;
		foreach ( var surface in model.Surfaces )
		{
			surface.UpdateNormals = true;
			foreach ( var vertex in surface.BaseLocalVertices )
			{
				min = Mathf.Min( min, vertex.Z );
				max = Mathf.Max( max, vertex.Z );
			}
		}
		int behind = Mathf.FloorToInt( -min / step ) + 1;
		var bends = new Vector3[behind + Mathf.FloorToInt( max / step ) + 2];
		var mesh = new ArrayMesh();
		shell.Mesh = mesh;

		// 00449eb5 builds the 4096-entry trigonometry table. The PC
		// rotations 004314f0 and 00431570 use nearest integer indices.
		static float Angle( float angle ) => Mathf.Round( angle * (4096 / Mathf.Tau) ) * (Mathf.Tau / 4096);

		Vector2[] Deform( int index, Vector3[] destination )
		{
			var surface = model.Surfaces[index];
			for ( int v = 0; v < destination.Length; v++ )
			{
				var source = surface.BaseLocalVertices[v];
				float offset = behind + source.Z / step;
				int first = Mathf.FloorToInt( offset );
				var bend = bends[first].Lerp( bends[first + 1], offset - first );
				// Add the elevation before rotation, independently of the
				// root's fYOffset. Pitch first in game axes, then yaw.
				var (sx, cx) = MathF.SinCos( Angle( bend.Y ) );
				var (sy, cy) = MathF.SinCos( Angle( bend.X ) );
				float y = source.Y + bend.Z;
				float z = y * sx + source.Z * cx;
				var point = new N.Vector3( source.X * cy + z * sy, y * cx - source.Z * sx, z * cy - source.X * sy );
				destination[v] = TransformModelPoint( point, model.Transforms[0] );
			}
			return surface.Uvs;
		}

		return (at, direction) =>
		{
			float sample = at / step;
			int centre = Mathf.Min( count - 1, Mathf.FloorToInt( sample ) );
			float fraction = sample - centre;
			var pivot = path[centre].Lerp( path[centre + 1], fraction );
			var heading = new Vector2( -direction.Z, direction.X );
			float trackYaw = Angle( Mathf.LerpAngle( yawAt[centre], yawAt[centre + 1], fraction ) );
			float projection = heading.Dot( new Vector2( Mathf.Cos( trackYaw ), Mathf.Sin( trackYaw ) ) );
			float inclination = Mathf.Atan2( direction.Y, projection );
			// 00438ab0. Behind the pivot, reverse the chord so it points in
			// the direction of travel. Both angular differences stop at 90°.
			for ( int i = 0; i < bends.Length; i++ )
			{
				int j = centre + i - behind;
				if ( j < 0 || j >= count )
				{
					bends[i] = Vector3.Zero;
					continue;
				}
				float height = Mathf.Lerp( lift[j], lift[j + 1], fraction );
				var chord = path[j].Lerp( path[j + 1], fraction ) - pivot;
				if ( j < centre ) chord = -chord;
				var flat = new Vector2( -chord.Z, chord.X );
				float yaw = Mathf.Atan2( heading.Cross( flat ), Mathf.Max( 0, heading.Dot( flat ) ) );
				float pitch = inclination - Mathf.Atan2( chord.Y, flat.Length() );
				bends[i] = j == centre ? new Vector3( 0, 0, height )
					: new Vector3( yaw, Mathf.Clamp( pitch, -Mathf.Pi / 2, Mathf.Pi / 2 ), height );
			}
			UploadPose( shell, mesh, model.Surfaces, model.Transforms, _ => true, Deform );
		};
	}
}
