using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace OpenTP;

public partial class ModelFile
{
	/// <summary>Cubic Bezier route stored in a base model (header +0xAC), in model coordinates.</summary>
	public sealed record PathSpline( Vector3[] Points, bool Closed )
	{
		/// <summary>Evaluates the route at a percentage of its length (Game.exe 004DE1F0, 004E24A0).</summary>
		public Vector3 Sample( float percent )
		{
			var (p0, p1, p2, p3, t) = Segment( percent );
			float s = 1 - t;
			return s*s*s*p0 + 3*s*s*t*p1 + 3*s*t*t*p2 + t*t*t*p3;
		}

		/// <summary>Direction of increasing percentage, not normalized (Game.exe 004E2670).</summary>
		public Vector3 Tangent( float percent )
		{
			var (p0, p1, p2, p3, t) = Segment( percent );
			float s = 1 - t;
			return 3*s*s*(p1 - p0) + 6*s*t*(p2 - p1) + 3*t*t*(p3 - p2);
		}

		private (Vector3, Vector3, Vector3, Vector3, float) Segment( float percent )
		{
			int count = Points.Length, segments = count / 3;
			float parameter = (Closed ? segments : segments - 1) * ((percent + 1000f) % 100f) * 0.01f;
			int segment = (int)parameter;
			int k = segment * 3;
			return (Points[k % count], Points[(k+1) % count], Points[(k+2) % count], Points[(k+3) % count],
				parameter - segment);
		}
	}

	/// <summary>Per-tick route percentage of one animated node (track flag 0x200, descriptor +0x24).</summary>
	public sealed record CompactPathTrack( int NodeIndex, int Start, float[] Percent )
	{
		/// <summary>Track flag 0x400: the route tangent replaces the node rotation.</summary>
		public bool Orient { get; init; }

		/// <summary>Track flag 0x8: keep the node's up axis instead of world up.</summary>
		public bool KeepUp { get; init; }

		/// <summary>Null outside the authored range, where the node keeps its position.</summary>
		public float? Sample( float tick )
		{
			float time = tick - Start;
			if ( time < 0 || time > Percent.Length ) return null;
			int index = Math.Min( (int)time, Percent.Length - 1 );
			float a = Percent[index], b = Percent[Math.Min( index + 1, Percent.Length - 1 )];
			// A step over half the route is a wrap, not a movement.
			return Math.Abs( b - a ) > 50f ? a : a + (b - a) * Math.Min( time - index, 1f );
		}
	}

	/// <summary>
	/// Routes of invisible nodes, such as a camera, by hierarchy node index. The frame
	/// maps the path parent's space to model space.
	/// </summary>
	public Dictionary<int, (PathSpline Route, Matrix4x4 Frame)> HelperRoutes { get; } = new();

	private void BindHelperRoutes( BinaryReader reader, Dictionary<uint, ParsedNode> nodes, List<Mesh> meshes )
	{
		long length = reader.BaseStream.Length, position = reader.BaseStream.Position;
		var ordered = new List<uint>( nodes.Keys );
		ordered.Sort();
		for ( int index = 0; index < ordered.Count; index++ )
		{
			var node = nodes[ordered[index]];
			if ( node.VisibleMeshIndex >= 0 || node.ParentOffset == 0 || !IsValidRange( node.ParentOffset, 0x54, length )
				|| (ReadUInt32At( reader, node.ParentOffset ) & 8) == 0
				|| ReadPathSpline( reader, ReadUInt16At( reader, node.ParentOffset + 0x52 ) ) is not {} route ) continue;
			var frame = Matrix4x4.Identity;
			var visited = new HashSet<uint>();
			for ( uint offset = node.ParentOffset; visited.Add( offset ) && nodes.TryGetValue( offset, out var parent ); offset = parent.ParentOffset )
			{
				if ( parent.VisibleMeshIndex >= 0 && parent.VisibleMeshIndex < meshes.Count )
				{
					frame *= meshes[parent.VisibleMeshIndex].TransformMatrix;
					break;
				}
				frame *= parent.TransformMatrix;
			}
			HelperRoutes[index] = (route, frame);
		}
		reader.BaseStream.Position = position;
	}

	public partial class Mesh
	{
		/// <summary>Route of this node, selected by its path parent (Game.exe 004DDAE0).</summary>
		public PathSpline? Route { get; set; }

		/// <summary>Maps the path parent's space to this mesh's collapsed local space.</summary>
		public Matrix4x4 RouteFrame { get; set; } = Matrix4x4.Identity;
	}

	// A node follows a route when its parent has flag 0x8; the parent's u16 at +0x52
	// indexes the 16-byte spline table at header +0xAC.
	private static void BindNodeRoutes( BinaryReader reader, Dictionary<uint, ParsedNode> nodes, List<Mesh> meshes )
	{
		long length = reader.BaseStream.Length, position = reader.BaseStream.Position;
		foreach ( var node in nodes.Values )
		{
			if ( node.VisibleMeshIndex < 0 || node.VisibleMeshIndex >= meshes.Count
				|| node.ParentOffset == 0 || !IsValidRange( node.ParentOffset, 0x54, length )
				|| (ReadUInt32At( reader, node.ParentOffset ) & 8) == 0
				|| !Matrix4x4.Invert( node.TransformMatrix, out var inverse ) ) continue;
			var mesh = meshes[node.VisibleMeshIndex];
			mesh.Route = ReadPathSpline( reader, ReadUInt16At( reader, node.ParentOffset + 0x52 ) );
			mesh.RouteFrame = inverse * mesh.TransformMatrix;
		}
		reader.BaseStream.Position = position;
	}

	// Spline entry: flags, u16 point count, u16, points offset, lengths offset.
	// Only the Bezier form (flag 2) is admitted.
	private static PathSpline? ReadPathSpline( BinaryReader reader, int index )
	{
		long length = reader.BaseStream.Length, position = reader.BaseStream.Position;
		if ( length < 0xb0 ) return null;
		try
		{
			uint table = ReadUInt32At( reader, 0xac );
			long entryOffset = table + 16L * index;
			if ( table < 0xb0 || !IsValidRange( (uint)entryOffset, 16, length ) ) return null;
			uint entry = (uint)entryOffset;
			uint flags = ReadUInt32At( reader, entry ), points = ReadUInt32At( reader, entry + 8 );
			int count = ReadUInt16At( reader, entry + 4 );
			if ( flags is not (2 or 3) || count < 6 || count % 3 != 0 || points < 0xb0
				|| !IsValidRange( points, 12L * count, length ) ) return null;
			var result = new Vector3[count];
			reader.BaseStream.Position = points;
			for ( int i = 0; i < count; i++ )
			{
				result[i] = new( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
				if ( !float.IsFinite( result[i].X + result[i].Y + result[i].Z ) ) return null;
			}
			return new PathSpline( result, (flags & 1) != 0 );
		}
		finally { reader.BaseStream.Position = position; }
	}

	private static CompactPathTrack? ReadPathTrack( BinaryReader reader, long length, uint descriptor, int node )
	{
		if ( descriptor == 0 || !IsValidRange( descriptor, 16, length ) ) return null;
		uint start = ReadUInt32At( reader, descriptor ), count = ReadUInt32At( reader, descriptor + 4 );
		uint values = ReadUInt32At( reader, descriptor + 12 );
		if ( start > ushort.MaxValue || count < 2 || count > ushort.MaxValue || !IsValidRange( values, 4L * count, length ) )
			return null;
		var percent = new float[count];
		reader.BaseStream.Position = values;
		for ( int i = 0; i < count; i++ )
		{
			percent[i] = reader.ReadSingle();
			// Water busm2 ends at 100.21; the native fmod wraps such overshoots.
			if ( !float.IsFinite( percent[i] ) || MathF.Abs( percent[i] ) > 200f ) return null;
		}
		return new CompactPathTrack( node, (int)start, percent );
	}
}
