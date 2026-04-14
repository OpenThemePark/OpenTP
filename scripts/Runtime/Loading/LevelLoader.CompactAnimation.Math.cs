using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private static Godot.Collections.Array BuildSurfaceArrays(
		Vector3[] vertices,
		Vector2[] uvs,
		Vector3[] normals,
		int[] indices,
		Color[]? colors = null )
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize( (int)Mesh.ArrayType.Max );
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.Color] = colors ?? BuildWhiteVertexColors( vertices.Length );
		arrays[(int)Mesh.ArrayType.Index] = indices;
		return arrays;
	}

	private static Color[] BuildWhiteVertexColors( int count )
	{
		var colors = new Color[count];
		for ( int i = 0; i < colors.Length; i++ )
			colors[i] = Colors.White;
		return colors;
	}

	private static Vector3[] CalculateSurfaceNormals( Vector3[] vertices, int[] indices )
	{
		var normals = new Vector3[vertices.Length];
		for ( int i = 0; i + 2 < indices.Length; i += 3 )
		{
			int ia = indices[i];
			int ib = indices[i + 1];
			int ic = indices[i + 2];
			var faceNormal = (vertices[ib] - vertices[ia]).Cross( vertices[ic] - vertices[ia] );
			if ( faceNormal.LengthSquared() > 0.000001f )
				faceNormal = faceNormal.Normalized();
			normals[ia] += faceNormal;
			normals[ib] += faceNormal;
			normals[ic] += faceNormal;
		}

		for ( int i = 0; i < normals.Length; i++ )
			normals[i] = normals[i].LengthSquared() > 0.000001f ? normals[i].Normalized() : Vector3.Up;
		return normals;
	}

	private static System.Numerics.Quaternion?[] BuildTransformRotationMap(
		OpenTPW.ModelFile.CompactTransformPlaybackData playback, float timeTicks, int meshCount )
	{
		var rotations = new System.Numerics.Quaternion?[meshCount];
		foreach ( var track in playback.Tracks )
		{
			int meshIndex = track.TargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= meshCount )
				meshIndex = track.FallbackTargetMeshIndex;
			if ( meshIndex < 0 || meshIndex >= meshCount )
				continue;

			var rotation = SampleRotationTrack( track, timeTicks );
			if ( rotation.HasValue )
				rotations[meshIndex] = rotation.Value;
		}
		return rotations;
	}

	private static float GetTransformPlaybackDurationTicks( OpenTPW.ModelFile.CompactTransformPlaybackData playback )
	{
		float maxTick = 0f;
		foreach ( var track in playback.Tracks )
		{
			if ( track.EndTimeMs > maxTick )
				maxTick = track.EndTimeMs;

			foreach ( var keyframe in track.RotationKeyframes )
			{
				if ( keyframe.TimeMs > maxTick )
					maxTick = keyframe.TimeMs;
			}
		}

		return System.Math.Max( 1f, maxTick );
	}

	private static System.Numerics.Quaternion? SampleRotationTrack( OpenTPW.ModelFile.CompactTransformTrack track, float timeTicks )
	{
		if ( track.RotationKeyframes.Length == 0 )
			return null;
		if ( track.RotationKeyframes.Length == 1 )
			return track.RotationKeyframes[0].Rotation;

		if ( timeTicks <= track.RotationKeyframes[0].TimeMs )
			return track.RotationKeyframes[0].Rotation;

		for ( int i = 0; i < track.RotationKeyframes.Length - 1; i++ )
		{
			var current = track.RotationKeyframes[i];
			var next = track.RotationKeyframes[i + 1];
			if ( timeTicks > next.TimeMs )
				continue;

			float span = System.Math.Max( 0.0001f, next.TimeMs - current.TimeMs );
			float t = (timeTicks - current.TimeMs) / span;
			return System.Numerics.Quaternion.Slerp( current.Rotation, next.Rotation, t );
		}

		return track.RotationKeyframes[^1].Rotation;
	}

	private static System.Numerics.Matrix4x4[] ComposeModelMeshTransforms(
		IReadOnlyList<System.Numerics.Matrix4x4> localTransforms,
		IReadOnlyList<int> parentIndices,
		IReadOnlyList<bool>? inheritParentBasis = null,
		System.Numerics.Quaternion?[]? localRotations = null,
		IReadOnlyList<OpenTPW.ModelFile.Mesh>? meshes = null )
		=> OpenTPW.ModelTransformComposer.ComposeMeshTransforms( localTransforms, parentIndices, inheritParentBasis, localRotations, meshes );

	private static System.Numerics.Matrix4x4[] NormalizeModelLocalTransforms( IReadOnlyList<OpenTPW.ModelFile.Mesh> meshes )
		=> OpenTPW.ModelTransformComposer.NormalizeLocalTransforms( meshes );

	private static Vector3 TransformModelPoint( System.Numerics.Vector3 point, System.Numerics.Matrix4x4 transform )
	{
		return GameToGodot( System.Numerics.Vector3.Transform( point, transform ) );
	}

	private static Vector3 TransformModelNormal( System.Numerics.Vector3 normal, System.Numerics.Matrix4x4 transform )
	{
		var worldNormal = System.Numerics.Vector3.TransformNormal( normal, transform );
		if ( worldNormal.LengthSquared() > 0.000001f )
			worldNormal = System.Numerics.Vector3.Normalize( worldNormal );
		return GameToGodot( worldNormal );
	}

	private MultiMeshInstance3D CreateCompactAnimationDebugMarkers( MeshInstance3D parent, string fileName, int surfaceCount, int markerCount )
	{
		var markerMesh = new SphereMesh
		{
			Radius = CompactAnimationDebugMarkerSize,
			Height = CompactAnimationDebugMarkerSize * 2.0f,
			RadialSegments = 6,
			Rings = 4,
		};

		var material = new StandardMaterial3D
		{
			AlbedoColor = new Color( 1.0f, 0.1f, 0.1f, 1.0f ),
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			NoDepthTest = false,
		};
		markerMesh.Material = material;

		var multimesh = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			InstanceCount = markerCount,
			VisibleInstanceCount = markerCount,
			Mesh = markerMesh,
		};

		var instance = new MultiMeshInstance3D
		{
			Name = $"{System.IO.Path.GetFileNameWithoutExtension( fileName )}_debug_markers",
			Multimesh = multimesh,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		instance.SetMeta( "dbg_anim_marker_count", markerCount );
		instance.SetMeta( "dbg_anim_marker_surfaces", surfaceCount );
		parent.AddChild( instance );
		return instance;
	}
}
