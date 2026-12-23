using Godot;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using N = System.Numerics;

// Uploads an animated pose. Surfaces the clip does not move are left alone and the
// others are updated in place; the mesh is rebuilt only when its triangles or bounds
// change. Lit surfaces also update their normals as the geometry deforms.
public partial class LevelLoader
{
	private sealed class MeshUpload
	{
		public int[][] Indices = null!;
		public Vector3[][] Vertices = null!;
		public Vector2[][] Uvs = null!;
		public byte[]?[] Attributes = null!;
		public Aabb[] Bounds = null!;
		public int[][] SourceMeshes = null!;
		public bool[] Deformed = null!;
		public N.Matrix4x4[] Transforms = null!;
	}

	private const float BoundsSlack = 4f;
	private readonly ConditionalWeakTable<ArrayMesh, MeshUpload> _meshUploads = new();
	// The headless renderer drops region updates, so tests there need full rebuilds.
	private static readonly Lazy<bool> CanUpdateRegions = new( () => DisplayServer.GetName() != "headless" );

	/// <summary>Call after writing a mesh by another path.</summary>
	private void ForgetMeshUpload( ArrayMesh mesh ) => _meshUploads.Remove( mesh );

	private void UploadPose( MeshInstance3D instance, ArrayMesh mesh, SurfaceAnimationBuffer[] surfaces,
		N.Matrix4x4[] transforms, Func<int, bool> deformed, Func<int, Vector3[], Vector2[]> deform )
	{
		_meshUploads.TryGetValue( mesh, out var last );
		bool rebuild = last == null || !CanUpdateRegions.Value || mesh.GetSurfaceCount() != surfaces.Length ||
			last.Indices.Length != surfaces.Length || last.Transforms.Length != transforms.Length;

		var indices = new int[surfaces.Length][];
		for ( int s = 0; s < surfaces.Length; s++ )
		{
			indices[s] = VisibleIndices( instance, surfaces[s] );
			rebuild |= !rebuild && !indices[s].AsSpan().SequenceEqual( last!.Indices[s] );
		}

		var vertices = new Vector3[surfaces.Length][];
		var uvs = new Vector2[surfaces.Length][];
		var moved = new bool[surfaces.Length];
		var isDeformed = new bool[surfaces.Length];
		for ( int s = 0; s < surfaces.Length; s++ )
		{
			isDeformed[s] = deformed( s );
			moved[s] = rebuild || isDeformed[s] || last!.Deformed[s] || last.Vertices[s].Length != surfaces[s].BaseVertices.Length ||
				last.SourceMeshes[s].Any( m => (uint)m < transforms.Length && transforms[m] != last.Transforms[m] );
			if ( !moved[s] ) continue;
			(vertices[s], uvs[s]) = Grounded( instance, s, Pose( surfaces[s], s, transforms, deform ) );
			rebuild |= !rebuild && !BoundsHold( last!.Bounds[s], BoundsOf( vertices[s] ) );
		}

		if ( rebuild )
		{
			for ( int s = 0; s < surfaces.Length; s++ )
				if ( !moved[s] ) (vertices[s], uvs[s]) = Grounded( instance, s, Pose( surfaces[s], s, transforms, deform ) );
			BuildPose( instance, mesh, surfaces, transforms, vertices, uvs, indices, isDeformed );
			return;
		}

		for ( int s = 0; s < surfaces.Length; s++ )
		{
			if ( !moved[s] ) continue;
			if ( !vertices[s].AsSpan().SequenceEqual( last!.Vertices[s] ) )
			{
				mesh.SurfaceUpdateVertexRegion( s, 0, MemoryMarshal.AsBytes( vertices[s].AsSpan() ).ToArray() );
				if ( surfaces[s].UpdateNormals )
					UpdatePoseNormals( mesh, s, CalculateSurfaceNormals( vertices[s], indices[s] ) );
			}
			if ( !uvs[s].AsSpan().SequenceEqual( last.Uvs[s] ) && !UpdateUvs( mesh, s, uvs[s], last ) )
			{
				for ( int other = 0; other < surfaces.Length; other++ )
					if ( !moved[other] ) (vertices[other], uvs[other]) = Grounded( instance, other, Pose( surfaces[other], other, transforms, deform ) );
				BuildPose( instance, mesh, surfaces, transforms, vertices, uvs, indices, isDeformed );
				return;
			}
			last.Vertices[s] = vertices[s];
			last.Uvs[s] = uvs[s];
		}
		last!.Deformed = isDeformed;
		last.Transforms = transforms;
		for ( int s = 0; s < surfaces.Length; s++ )
			instance.SetSurfaceOverrideMaterial( s, surfaces[s].Material );
	}

	private (Vector3[], Vector2[]) Grounded( MeshInstance3D instance, int surface, (Vector3[] Vertices, Vector2[] Uvs) pose )
	{
		KeepGrounded( instance, surface, pose.Vertices );
		return pose;
	}

	private static (Vector3[], Vector2[]) Pose( SurfaceAnimationBuffer surface, int index,
		N.Matrix4x4[] transforms, Func<int, Vector3[], Vector2[]> deform )
	{
		var vertices = new Vector3[surface.BaseVertices.Length];
		for ( int i = 0; i < vertices.Length; i++ )
		{
			int mesh = surface.SourceMeshIndices[i];
			vertices[i] = (uint)mesh < transforms.Length
				? TransformModelPoint( surface.BaseLocalVertices[i], transforms[mesh] )
				: surface.BaseVertices[i];
		}
		return (vertices, deform( index, vertices ));
	}

	private void BuildPose( MeshInstance3D instance, ArrayMesh mesh, SurfaceAnimationBuffer[] surfaces,
		N.Matrix4x4[] transforms, Vector3[][] vertices, Vector2[][] uvs, int[][] indices, bool[] deformed )
	{
		// The advisor is drawn in a separate world. Its local vertices do
		// not refer to park tiles or their lighting.
		bool advisor = instance.GetParent()?.HasMeta( "advisor_dialogue" ) == true;
		mesh.ClearSurfaces();
		for ( int s = 0; s < surfaces.Length; s++ )
		{
			mesh.AddSurfaceFromArrays( Mesh.PrimitiveType.Triangles,
				BuildSurfaceArrays( vertices[s], uvs[s], CalculateSurfaceNormals( vertices[s], indices[s] ),
					indices[s], advisor ? null : BuildTerrainVertexBrightnessColors( instance, vertices[s] ) ) );
			instance.SetSurfaceOverrideMaterial( s, surfaces[s].Material );
		}
		// Small movements stay inside the built bounds plus this margin.
		instance.ExtraCullMargin = BoundsSlack;
		_meshUploads.AddOrUpdate( mesh, new MeshUpload
		{
			Indices = indices,
			Vertices = vertices,
			Uvs = uvs,
			Attributes = new byte[surfaces.Length][],
			Bounds = vertices.Select( BoundsOf ).ToArray(),
			SourceMeshes = surfaces.Select( s => s.SourceMeshIndices.Distinct().ToArray() ).ToArray(),
			Deformed = deformed,
			Transforms = transforms,
		} );
	}

	// BuildSurfaceArrays supplies float3 positions and normal-only data.
	// Godot stores normals as two unsigned 16-bit octahedral coordinates.
	private static void UpdatePoseNormals( ArrayMesh mesh, int surface, Vector3[] normals )
	{
		var format = (RenderingServer.ArrayFormat)(long)mesh.SurfaceGetFormat( surface );
		int offset = (int)RenderingServer.MeshSurfaceGetFormatOffset( format, normals.Length, (int)Mesh.ArrayType.Normal );
		int stride = (int)RenderingServer.MeshSurfaceGetFormatNormalTangentStride( format, normals.Length );
		var data = new byte[normals.Length * stride];
		for ( int i = 0; i < normals.Length; i++ )
		{
			var encoded = normals[i].OctahedronEncode();
			uint packed = (uint)(encoded.X * 65535) | ((uint)(encoded.Y * 65535) << 16);
			MemoryMarshal.Write( data.AsSpan( i * stride ), in packed );
		}
		mesh.SurfaceUpdateVertexRegion( surface, offset, data );
	}

	private static bool UpdateUvs( ArrayMesh mesh, int surface, Vector2[] uvs, MeshUpload upload )
	{
		var format = (RenderingServer.ArrayFormat)(long)mesh.SurfaceGetFormat( surface );
		var data = upload.Attributes[surface] ??=
			RenderingServer.MeshGetSurface( mesh.GetRid(), surface )["attribute_data"].AsByteArray();
		int offset = (int)RenderingServer.MeshSurfaceGetFormatOffset( format, uvs.Length, (int)Mesh.ArrayType.TexUV );
		int stride = (int)RenderingServer.MeshSurfaceGetFormatAttributeStride( format, uvs.Length );
		if ( data.Length < stride * uvs.Length ) return false;
		for ( int i = 0; i < uvs.Length; i++ )
			MemoryMarshal.Write( data.AsSpan( i * stride + offset ), in uvs[i] );
		mesh.SurfaceUpdateAttributeRegion( surface, 0, data );
		return true;
	}

	private static Aabb BoundsOf( Vector3[] vertices )
	{
		if ( vertices.Length == 0 ) return default;
		Vector3 min = vertices[0], max = vertices[0];
		foreach ( var v in vertices )
		{
			min = min.Min( v );
			max = max.Max( v );
		}
		return new Aabb( min, max - min );
	}

	// Picking and culling read the built bounds: rebuild once the pose leaves them
	// or shrinks well inside them.
	private static bool BoundsHold( Aabb built, Aabb now )
		=> built.Grow( BoundsSlack ).Encloses( now ) && now.Grow( BoundsSlack * 4 ).Encloses( built );
}
