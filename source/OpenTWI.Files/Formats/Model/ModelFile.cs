using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace OpenTPW;

public partial class ModelFile : BaseFormat
{
	public List<Mesh> Meshes { get; private set; }
	public IReadOnlyList<HierarchyNodeInfo> HierarchyNodes { get; private set; } = Array.Empty<HierarchyNodeInfo>();
	public CompactAnimationData? CompactAnimation { get; private set; }

	/// <summary>
	/// Set when the file has a compact-animation header that we can't decode as morph or
	/// transform (e.g. texture-swap M-files like waterm.MD2).  Carries just the frame timing
	/// so callers can implement the animation themselves.
	/// </summary>
	public UnknownAnimationTiming? TextureAnimationTiming { get; private set; }

	public sealed class UnknownAnimationTiming
	{
		public int FrameCount { get; init; }
		public int FrameDurationMs { get; init; }
	}

	public ModelFile( Stream stream )
	{
		ReadFromStream( stream );
	}

	public ModelFile( string path )
	{
		ReadFromFile( path );
	}

	public struct Vertex
	{
		public Vector3 Position { get; set; }
		public uint TextureIndex { get; set; }
	}

	public class Mesh
	{
		public string Name { get; set; }
		public uint VertexOffset { get; set; }
		public uint UvOffset { get; set; }
		public uint VertCnt { get; set; }
		public uint MaterialOffset { get; set; }
		public uint FaceOffset { get; set; }
		public uint FaceCount { get; set; }
		public uint VertexCount { get; set; }
		public uint VertexOrderLen { get; set; }
		public uint VertexOrderOffset { get; set; }
		public Vertex[] Vertices { get; set; }
		public uint[] Indices { get; set; }
		public Vector2[] TexCoords { get; set; }
		public Matrix4x4 TransformMatrix { get; set; }
		public MaterialData[] Materials { get; set; }

		public Vector3[] Normals { get; set; }

		/// <summary>
		/// Index of the parent mesh in the Meshes list, or -1 if this is a root mesh.
		/// Transform-only helper nodes from the source file are collapsed into the mesh's
		/// local TransformMatrix during parsing, so this points at the nearest renderable parent.
		/// Runtime composition is based on observed asset behavior rather than a fully
		/// verified original-engine rule: child meshes inherit parent translation, while
		/// each mesh keeps its own local basis from TransformMatrix.
		/// </summary>
		public int ParentIndex { get; set; } = -1;

		/// <summary>
		/// True when one or more hidden transform-only helper nodes were collapsed into this
		/// mesh's local TransformMatrix while resolving the hierarchy.
		/// </summary>
		public bool HasCollapsedHelperParent { get; set; }
	}

	private sealed class ParsedNode
	{
		public required uint Offset { get; init; }
		public required uint ParentOffset { get; init; }
		public required uint SiblingOffset { get; init; }
		public required uint ChildOffset { get; init; }
		public required Matrix4x4 TransformMatrix { get; init; }
		public required string Name { get; init; }
		public int VisibleMeshIndex { get; set; } = -1;
	}

	public struct FrameData
	{
		public uint Value;
		public uint MustBeZero;
		public ushort Pad;
		public ushort willBe1;
		public uint FrameNameOff;
	}

	public class MaterialData
	{
		public uint FrameOffset;
		public ushort a;
		public ushort b;
		public ushort StartIndex;
		public ushort EndIndex;
		public uint Pad;

		public string Name;
		public uint Flags;
	}

	public sealed class HierarchyNodeInfo
	{
		public required int Index { get; init; }
		public required uint Offset { get; init; }
		public required string Name { get; init; }
		public required int ParentIndex { get; init; }
		public required int VisibleMeshIndex { get; init; }
		public bool IsRenderable => VisibleMeshIndex >= 0;
	}

	protected override void ReadFromStream( Stream stream )
	{
		CompactAnimation = null;
		TextureAnimationTiming = null;
		Meshes = new List<Mesh>();
		HierarchyNodes = Array.Empty<HierarchyNodeInfo>();

		using ( BinaryReader reader = new BinaryReader( stream, Encoding.ASCII, true ) )
		{
			reader.BaseStream.Seek( 0x70, SeekOrigin.Begin );
			uint meshPtrProbe = reader.ReadUInt32();
			if ( meshPtrProbe == 0 && TryReadCompactAnimation( reader ) )
			{
				return;
			}

			// Compact-animation sidecars do not contain a normal mesh table. If compact decode
			// failed, bail out here instead of continuing into geometry parsing with bogus offsets.
			if ( meshPtrProbe == 0 )
			{
				throw new InvalidDataException( "Unsupported compact-animation MD2 payload." );
			}

			if ( stream.Length < 0x74 )
			{
				throw new InvalidDataException( "MD2 file is truncated." );
			}

			reader.BaseStream.Seek( 0x44, SeekOrigin.Begin );
			ushort meshCntProbe = reader.ReadUInt16();
			if ( meshCntProbe == 0 )
			{
				return;
			}

			if ( meshPtrProbe >= stream.Length )
			{
				throw new InvalidDataException( $"Mesh table offset {meshPtrProbe} is outside the file." );
			}

			long meshTableBytes = (long)meshCntProbe * 160;
			if ( meshPtrProbe + meshTableBytes > stream.Length )
			{
				throw new InvalidDataException( $"Mesh table overruns the file ({meshCntProbe} meshes)." );
			}

			reader.BaseStream.Seek( 0x50, SeekOrigin.Begin );
			uint textureListOffsetProbe = reader.ReadUInt32();
			reader.BaseStream.Seek( 0x54, SeekOrigin.Begin );
			uint frameListOffsetProbe = reader.ReadUInt32();
			reader.BaseStream.Seek( 0x36, SeekOrigin.Begin );
			ushort frameCountProbe = reader.ReadUInt16();

			if ( frameCountProbe > 0 )
			{
				long frameListBytes = (long)frameCountProbe * 12;
				long textureNameBytes = (long)frameCountProbe * 20;
				if ( frameListOffsetProbe >= stream.Length || frameListOffsetProbe + frameListBytes > stream.Length )
					throw new InvalidDataException( $"Frame list offset {frameListOffsetProbe} is outside the file." );
				if ( textureListOffsetProbe >= stream.Length || textureListOffsetProbe + textureNameBytes > stream.Length )
					throw new InvalidDataException( $"Texture list offset {textureListOffsetProbe} is outside the file." );
			}

			reader.BaseStream.Seek( 0x50, SeekOrigin.Begin );
			uint off2 = reader.ReadUInt32();

			reader.BaseStream.Seek( 0x36, SeekOrigin.Begin );
			ushort frameCount = reader.ReadUInt16();

			long textureNameTableOffset = off2 + ( 8L * frameCount );
			if ( frameCount > 0 && ( textureNameTableOffset < 0 || textureNameTableOffset + ( 20L * frameCount ) > stream.Length ) )
			{
				throw new InvalidDataException( $"Texture name table offset {textureNameTableOffset} is outside the file." );
			}

			reader.BaseStream.Seek( textureNameTableOffset, SeekOrigin.Begin );

			List<string> textures = new();
			for ( int i = 0; i < frameCount; i++ )
			{
				var texName = Encoding.ASCII.GetString( reader.ReadBytes( 20 ) ).TrimEnd( '\0' ).Trim();
				textures.Add( texName );
			}

			reader.BaseStream.Seek( 0x44, SeekOrigin.Begin );
			ushort meshCnt = reader.ReadUInt16();

			reader.BaseStream.Seek( 0x50, SeekOrigin.Begin );
			uint textureListOffset = reader.ReadUInt32();

			reader.BaseStream.Seek( 0x54, SeekOrigin.Begin );
			uint frameListOffset = reader.ReadUInt32();

			reader.BaseStream.Seek( frameListOffset, SeekOrigin.Begin );
			List<FrameData> frameData = new();
			for ( int i = 0; i < frameCount; ++i )
			{
				frameData.Add( new()
				{
					Value = reader.ReadUInt32(),
					MustBeZero = reader.ReadUInt32(),
					Pad = reader.ReadUInt16(),
					willBe1 = reader.ReadUInt16(),
					FrameNameOff = reader.ReadUInt32()
				} );
			}

			reader.BaseStream.Seek( 0x70, SeekOrigin.Begin );
			uint meshPtr = reader.ReadUInt32();

			reader.BaseStream.Seek( meshPtr, SeekOrigin.Begin );

			Meshes = new List<Mesh>( meshCnt );
			var parsedNodes = new Dictionary<uint, ParsedNode>();

			for ( int meshIdx = 0; meshIdx < meshCnt; meshIdx++ )
			{
				uint nodeOffset = meshPtr + (uint)(160 * meshIdx);
				reader.BaseStream.Seek( nodeOffset, SeekOrigin.Begin );

				// Mesh node header: flags(4), parentOffset(4), siblingOffset(4), childOffset(4)
				_ = reader.ReadUInt32(); // flags
				uint parentOffset = reader.ReadUInt32();
				uint siblingOffset = reader.ReadUInt32();
				uint childOffset = reader.ReadUInt32();

				// Read mat4
				Matrix4x4 transformMatrix;

				{
					var ma = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
					var mb = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
					var mc = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
					var md = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
					transformMatrix = new Matrix4x4(
						ma.X, ma.Y, ma.Z, ma.W,
						mb.X, mb.Y, mb.Z, mb.W,
						mc.X, mc.Y, mc.Z, mc.W,
						md.X, md.Y, md.Z, md.W
					);
				}

				uint texIndex = reader.ReadUInt32();
				uint nOff = reader.ReadUInt32();
				ushort vertexCount = reader.ReadUInt16();
				ushort materialCount = reader.ReadUInt16();
				ushort faceCount = reader.ReadUInt16();
				ushort vertexOrderLength = reader.ReadUInt16();
				uint vertexOffset = reader.ReadUInt32();
				_ = reader.ReadUInt32();
				uint uvOffset = reader.ReadUInt32();
				uint materialOffset = reader.ReadUInt32();
				uint faceOffset = reader.ReadUInt32();
				reader.BaseStream.Seek( 32, SeekOrigin.Current ); // Skip _idk2 to _37
				uint vertexOrderOffset = reader.ReadUInt32();
				reader.BaseStream.Seek( 8, SeekOrigin.Current ); // Skip _38 and _39

				reader.BaseStream.Seek( nOff, SeekOrigin.Begin );
				string name = "";
				char c;

				do
				{
					c = reader.ReadChar();
					name += c;
				} while ( c != '\0' );

				reader.BaseStream.Seek( materialOffset, SeekOrigin.Begin );
				List<MaterialData> materials = new();

				for ( int i = 0; i < materialCount; ++i )
				{
					materials.Add( new()
					{
						FrameOffset = reader.ReadUInt32(),
						a = reader.ReadUInt16(),
						b = reader.ReadUInt16(),
						StartIndex = reader.ReadUInt16(),
						EndIndex = reader.ReadUInt16(),
						Pad = reader.ReadUInt32()
					} );
				}

				foreach ( var material in materials )
				{
					// start at texIdOffset, divide by 8 to get index
					uint frameId = (material.FrameOffset - textureListOffset) / 8;
					var frame = frameData[(int)frameId];

					reader.BaseStream.Seek( frame.FrameNameOff, SeekOrigin.Begin );
					var texName = Encoding.ASCII.GetString( reader.ReadBytes( 20 ) ).TrimEnd( '\0' ).Trim();
					var texture = Path.GetFileNameWithoutExtension( texName );

					material.Name = texture;

					reader.BaseStream.Seek( material.FrameOffset, SeekOrigin.Begin );
					material.Flags = reader.ReadUInt32();
				}

				Meshes.Add( new Mesh
				{
					Name = name,
					VertCnt = materialCount,
					UvOffset = uvOffset,
					VertexOffset = vertexOffset,
					MaterialOffset = materialOffset,
					FaceOffset = faceOffset,
					FaceCount = faceCount,
					VertexCount = vertexCount,
					VertexOrderLen = vertexOrderLength,
					VertexOrderOffset = vertexOrderOffset,
					TransformMatrix = transformMatrix,
					Materials = materials.ToArray(),
					ParentIndex = -1,
				} );

				parsedNodes[nodeOffset] = new ParsedNode
				{
					Offset = nodeOffset,
					ParentOffset = parentOffset,
					SiblingOffset = siblingOffset,
					ChildOffset = childOffset,
					TransformMatrix = transformMatrix,
					Name = name,
					VisibleMeshIndex = meshIdx,
				};
			}

			ResolveNodeHierarchy( reader, stream.Length, parsedNodes, Meshes );
			HierarchyNodes = BuildHierarchyNodes( parsedNodes );

			// Process mesh data
			for ( int meshIdx = 0; meshIdx < Meshes.Count; meshIdx++ )
			{
				Mesh mesh = Meshes[meshIdx];
				uint meshPosEnd = (meshIdx + 1 < Meshes.Count) ? Meshes[meshIdx + 1].VertexOffset : Meshes[0].MaterialOffset;
				uint cnt = (meshPosEnd - mesh.VertexOffset) / (3 * 4 * 4);

				reader.BaseStream.Seek( mesh.UvOffset, SeekOrigin.Begin );
				List<Vector2> uvs = new List<Vector2>();
				uint uvCnt = mesh.VertexOrderLen;
				if ( uvCnt % 4 != 0 )
				{
					uvCnt += (uint)(4 - (uvCnt % 4));
				}

				while ( uvCnt > 0 )
				{
					int elem = (int)Math.Min( uvCnt, 4 );
					Vector2[] points = new Vector2[elem];

					for ( int i = 0; i < elem; i++ )
						points[i].X = reader.ReadSingle();
					for ( int i = 0; i < elem; i++ )
						points[i].Y = reader.ReadSingle();

					uvs.AddRange( points );
					uvCnt -= (uint)elem;
				}

				mesh.TexCoords = uvs.ToArray();

				reader.BaseStream.Seek( mesh.VertexOffset, SeekOrigin.Begin );

				List<Vector3> vertices = new List<Vector3>();
				uint c = mesh.VertexCount;
				if ( c % 4 != 0 )
				{
					c += (uint)(4 - (c % 4));
				}

				while ( c > 0 )
				{
					int elem = (int)Math.Min( c, 4 );
					Vector3[] points = new Vector3[elem];

					for ( int i = 0; i < elem; i++ )
						points[i].X = reader.ReadSingle();
					for ( int i = 0; i < elem; i++ )
						points[i].Y = reader.ReadSingle();
					for ( int i = 0; i < elem; i++ )
						points[i].Z = reader.ReadSingle();

					vertices.AddRange( points );
					c -= (uint)elem;
				}

				// Read vertex order
				reader.BaseStream.Seek( mesh.VertexOrderOffset, SeekOrigin.Begin );
				ushort[] vertexOrder = new ushort[mesh.VertexOrderLen];
				for ( int i = 0; i < mesh.VertexOrderLen; i++ )
				{
					vertexOrder[i] = reader.ReadUInt16();
				}

				// Re-order vertices
				Vertex[] reorderedVertices = new Vertex[vertexOrder.Length];
				for ( int i = 0; i < vertexOrder.Length; i++ )
				{
					int textureIndex = 0;
					for ( int j = 0; j < mesh.Materials.Length; ++j )
					{
						if ( i >= mesh.Materials[j].StartIndex && i <= mesh.Materials[j].EndIndex )
						{
							textureIndex = j;
							break;
						}
					}

					var vertex = new Vertex()
					{
						Position = vertices[vertexOrder[i]],
						TextureIndex = (uint)textureIndex
					};

					reorderedVertices[i] = vertex;
				}

				mesh.Vertices = reorderedVertices;

				// Parse face data
				reader.BaseStream.Seek( mesh.FaceOffset, SeekOrigin.Begin );
				List<uint> indices = new List<uint>();

				for ( int i = 0; i < mesh.FaceCount; i++ )
				{
					reader.ReadUInt16(); // Skip _ptr
					ushort _a = reader.ReadUInt16();
					ushort _b = reader.ReadUInt16();
					ushort _c = reader.ReadUInt16();

					// Reverse winding order
					indices.Add( (uint)_a );
					indices.Add( (uint)_b );
					indices.Add( (uint)_c );
				}

				mesh.Indices = indices.ToArray();

				CalculateNormals( mesh );
			}
		}
	}

	private static void ResolveNodeHierarchy(
		BinaryReader reader,
		long streamLength,
		Dictionary<uint, ParsedNode> parsedNodes,
		List<Mesh> meshes )
	{
		var pendingOffsets = new Queue<uint>();
		EnqueueLinkedNodeOffsets( parsedNodes.Values, parsedNodes, pendingOffsets );

		while ( pendingOffsets.Count > 0 )
		{
			uint offset = pendingOffsets.Dequeue();
			if ( parsedNodes.ContainsKey( offset ) )
				continue;
			if ( !TryReadHelperNode( reader, streamLength, offset, parsedNodes, out var helperNode ) )
				continue;

			parsedNodes[offset] = helperNode;
			EnqueueLinkedNodeOffsets( new[] { helperNode }, parsedNodes, pendingOffsets );
		}

		foreach ( var node in parsedNodes.Values )
		{
			if ( node.VisibleMeshIndex < 0 || node.VisibleMeshIndex >= meshes.Count )
				continue;

			var collapsedTransform = node.TransformMatrix;
			int resolvedParentIndex = -1;
			bool hasCollapsedHelperParent = false;
			uint parentOffset = node.ParentOffset;
			var visited = new HashSet<uint> { node.Offset };

			while ( parentOffset != 0 && visited.Add( parentOffset ) )
			{
				if ( !parsedNodes.TryGetValue( parentOffset, out var parentNode ) )
					break;

				if ( parentNode.VisibleMeshIndex >= 0 && parentNode.VisibleMeshIndex < meshes.Count )
				{
					resolvedParentIndex = parentNode.VisibleMeshIndex;
					break;
				}

				hasCollapsedHelperParent = true;
				collapsedTransform = ComposeHiddenHelperTransform( collapsedTransform, parentNode.TransformMatrix );
				parentOffset = parentNode.ParentOffset;
			}

			meshes[node.VisibleMeshIndex].TransformMatrix = collapsedTransform;
			meshes[node.VisibleMeshIndex].ParentIndex = resolvedParentIndex;
			meshes[node.VisibleMeshIndex].HasCollapsedHelperParent = hasCollapsedHelperParent;
		}
	}

	private static IReadOnlyList<HierarchyNodeInfo> BuildHierarchyNodes( Dictionary<uint, ParsedNode> parsedNodes )
	{
		var ordered = parsedNodes.Values
			.OrderBy( node => node.Offset )
			.ToArray();
		var indexByOffset = ordered
			.Select( (node, index) => (node.Offset, index) )
			.ToDictionary( pair => pair.Offset, pair => pair.index );

		var result = new HierarchyNodeInfo[ordered.Length];
		for ( int i = 0; i < ordered.Length; i++ )
		{
			var node = ordered[i];
			result[i] = new HierarchyNodeInfo
			{
				Index = i,
				Offset = node.Offset,
				Name = node.Name,
				ParentIndex = node.ParentOffset != 0 && indexByOffset.TryGetValue( node.ParentOffset, out int parentIndex ) ? parentIndex : -1,
				VisibleMeshIndex = node.VisibleMeshIndex,
			};
		}

		return result;
	}

	private static void EnqueueLinkedNodeOffsets(
		IEnumerable<ParsedNode> nodes,
		Dictionary<uint, ParsedNode> knownNodes,
		Queue<uint> pendingOffsets )
	{
		foreach ( var node in nodes )
		{
			EnqueueLinkedNodeOffset( node.ParentOffset, knownNodes, pendingOffsets );
			EnqueueLinkedNodeOffset( node.SiblingOffset, knownNodes, pendingOffsets );
			EnqueueLinkedNodeOffset( node.ChildOffset, knownNodes, pendingOffsets );
		}
	}

	private static void EnqueueLinkedNodeOffset(
		uint offset,
		Dictionary<uint, ParsedNode> knownNodes,
		Queue<uint> pendingOffsets )
	{
		if ( offset == 0 || knownNodes.ContainsKey( offset ) )
			return;

		pendingOffsets.Enqueue( offset );
	}

	private static bool TryReadHelperNode(
		BinaryReader reader,
		long streamLength,
		uint offset,
		Dictionary<uint, ParsedNode> knownNodes,
		out ParsedNode helperNode )
	{
		helperNode = null!;
		const int HelperNodeSize = 88;
		if ( offset + HelperNodeSize > streamLength )
			return false;

		reader.BaseStream.Seek( offset, SeekOrigin.Begin );
		uint flags = reader.ReadUInt32();
		uint parentOffset = reader.ReadUInt32();
		uint siblingOffset = reader.ReadUInt32();
		uint childOffset = reader.ReadUInt32();

		var ma = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var mb = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var mc = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var md = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var transformMatrix = new Matrix4x4(
			ma.X, ma.Y, ma.Z, ma.W,
			mb.X, mb.Y, mb.Z, mb.W,
			mc.X, mc.Y, mc.Z, mc.W,
			md.X, md.Y, md.Z, md.W
		);
		uint nameOffset = reader.ReadUInt32();

		if ( !IsFiniteMatrix( transformMatrix ) )
			return false;
		if ( !TryReadNodeName( reader, streamLength, nameOffset, out string name ) )
			return false;

		int relationHits = 0;
		if ( parentOffset != 0 && IsLinkedToKnownNode( parentOffset, knownNodes ) )
			relationHits++;
		if ( siblingOffset != 0 && IsLinkedToKnownNode( siblingOffset, knownNodes ) )
			relationHits++;
		if ( childOffset != 0 && IsLinkedToKnownNode( childOffset, knownNodes ) )
			relationHits++;
		if ( relationHits == 0 && flags != 0x200 )
			return false;

		helperNode = new ParsedNode
		{
			Offset = offset,
			ParentOffset = parentOffset,
			SiblingOffset = siblingOffset,
			ChildOffset = childOffset,
			TransformMatrix = transformMatrix,
			Name = name,
			VisibleMeshIndex = -1,
		};
		return true;
	}

	private static bool IsLinkedToKnownNode( uint offset, Dictionary<uint, ParsedNode> knownNodes )
		=> knownNodes.ContainsKey( offset );

	private static bool IsFiniteMatrix( Matrix4x4 matrix )
	{
		return IsFinite( matrix.M11 ) && IsFinite( matrix.M12 ) && IsFinite( matrix.M13 ) && IsFinite( matrix.M14 ) &&
		       IsFinite( matrix.M21 ) && IsFinite( matrix.M22 ) && IsFinite( matrix.M23 ) && IsFinite( matrix.M24 ) &&
		       IsFinite( matrix.M31 ) && IsFinite( matrix.M32 ) && IsFinite( matrix.M33 ) && IsFinite( matrix.M34 ) &&
		       IsFinite( matrix.M41 ) && IsFinite( matrix.M42 ) && IsFinite( matrix.M43 ) && IsFinite( matrix.M44 );
	}

	private static bool IsFinite( float value )
		=> !float.IsNaN( value ) && !float.IsInfinity( value );

	private static Matrix4x4 ComposeHiddenHelperTransform( Matrix4x4 visibleTransform, Matrix4x4 helperTransform )
		=> visibleTransform * helperTransform;

	private static bool TryReadNodeName( BinaryReader reader, long streamLength, uint nameOffset, out string name )
	{
		name = string.Empty;
		if ( nameOffset == 0 || nameOffset >= streamLength )
			return false;

		reader.BaseStream.Seek( nameOffset, SeekOrigin.Begin );
		var chars = new List<byte>( 32 );
		while ( reader.BaseStream.Position < streamLength && chars.Count < 64 )
		{
			byte value = reader.ReadByte();
			if ( value == 0 )
				break;
			if ( value < 0x20 || value > 0x7E )
				return false;
			chars.Add( value );
		}

		if ( chars.Count == 0 )
			return false;

		name = Encoding.ASCII.GetString( chars.ToArray() );
		return true;
	}

	private void CalculateNormals( Mesh mesh )
	{
		Vector3[] normals = new Vector3[mesh.Vertices.Length];

		// Initialize all normals to zero
		for ( int i = 0; i < normals.Length; i++ )
		{
			normals[i] = Vector3.Zero;
		}

		// Calculate face normals and accumulate them for each vertex
		for ( int i = 0; i < mesh.Indices.Length; i += 3 )
		{
			uint i1 = mesh.Indices[i];
			uint i2 = mesh.Indices[i + 1];
			uint i3 = mesh.Indices[i + 2];

			Vector3 v1 = mesh.Vertices[i1].Position;
			Vector3 v2 = mesh.Vertices[i2].Position;
			Vector3 v3 = mesh.Vertices[i3].Position;

			Vector3 edge1 = v2 - v1;
			Vector3 edge2 = v3 - v1;

			Vector3 faceNormal = Vector3.Cross( edge1, edge2 );
			faceNormal = faceNormal.Normal; // Ensure face normal is unit length

			// Accumulate the face normal to all three vertices
			normals[i1] += faceNormal;
			normals[i2] += faceNormal;
			normals[i3] += faceNormal;
		}

		// Normalize all vertex normals to average them
		for ( int i = 0; i < normals.Length; i++ )
		{
			if ( normals[i] != Vector3.Zero )
				normals[i] = normals[i].Normal;
		}

		mesh.Normals = normals;
	}
}
