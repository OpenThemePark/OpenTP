using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace OpenTP;

public partial class ModelFile : BaseFormat
{
	public List<Mesh> Meshes { get; private set; } = new();
	public IReadOnlyList<HierarchyNodeInfo> HierarchyNodes { get; private set; } = Array.Empty<HierarchyNodeInfo>();
	public CompactAnimationData? CompactAnimation { get; private set; }
	public UnknownConstructAnimationData? UnknownConstructAnimation { get; private set; }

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

	public sealed class UnknownConstructAnimationData
	{
		public int FrameCount { get; init; }
		public int FrameDurationMs { get; init; }
		public UnknownConstructTrack[] Tracks { get; init; } = Array.Empty<UnknownConstructTrack>();
	}

	public sealed class UnknownConstructTrack
	{
		public int TrackIndex { get; init; }
		public int TargetMeshIndex { get; init; }
		public int StartTimeMs { get; init; }
		public int EndTimeMs { get; init; }
		public System.Numerics.Vector3[]? RawPositionKeyframes { get; init; }
		public int[]? BuildStepTicks { get; init; }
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

	public partial class Mesh
	{
		public string Name { get; set; } = string.Empty;
		public uint VertexOffset { get; set; }
		public uint UvOffset { get; set; }
		public uint VertCnt { get; set; }
		public uint MaterialOffset { get; set; }
		public uint FaceOffset { get; set; }
		public uint FaceCount { get; set; }
		public uint VertexCount { get; set; }
		public uint VertexOrderLen { get; set; }
		public uint VertexOrderOffset { get; set; }
		public ushort[] VertexOrder { get; set; } = Array.Empty<ushort>();
		public Vertex[] Vertices { get; set; } = Array.Empty<Vertex>();
		public uint[] Indices { get; set; } = Array.Empty<uint>();
		public Vector2[] TexCoords { get; set; } = Array.Empty<Vector2>();
		public Matrix4x4 TransformMatrix { get; set; }
		public MaterialData[] Materials { get; set; } = Array.Empty<MaterialData>();

		public Vector3[] Normals { get; set; } = Array.Empty<Vector3>();

		/// <summary>
		/// Index of the parent mesh in the Meshes list, or -1 if this is a root mesh.
		/// Transform-only helper nodes from the source file are collapsed into the mesh's
		/// local TransformMatrix during parsing, so this points at the nearest renderable parent.
		/// The original Game.exe hierarchy walker (FUN_00499b30) composes each node's local
		/// matrix with its current parent transform through FUN_004dbfc0; valid child links
		/// therefore inherit the complete parent transform.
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
		public bool IsAxisConversion { get; init; }
		public Matrix4x4 HelperFrame { get; set; } = Matrix4x4.Identity;
	}

	// A material slot can own several consecutive names, including a
	// fallback name after the last frame actually referenced by the keys.
	public Dictionary<int, string[]> TextureSequences { get; } = new();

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

		public string Name = string.Empty;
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
		public Matrix4x4 PositionBasis { get; init; } = Matrix4x4.Identity;
		/// <summary>Invisible ancestors as folded into the mesh transform; absolute position keys are relative to them.</summary>
		public Matrix4x4 HelperFrame { get; init; } = Matrix4x4.Identity;
	}

	private static bool TryResolveMaterialFrameIndex(
		uint frameOffset,
		uint textureListOffset,
		int frameCount,
		out int frameIndex )
	{
		frameIndex = -1;

		if ( frameCount <= 0 || frameOffset < textureListOffset )
			return false;

		long frameByteOffset = (long)frameOffset - textureListOffset;
		if ( frameByteOffset < 0 || frameByteOffset % 8 != 0 )
			return false;

		long candidateIndex = frameByteOffset / 8;
		if ( candidateIndex < 0 || candidateIndex >= frameCount )
			return false;

		frameIndex = (int)candidateIndex;
		return true;
	}

	private static uint SwapUInt16Words( uint value )
		=> (value >> 16) | (value << 16);

	private bool TryReadDynamicArrowVariant( BinaryReader reader, long streamLength )
	{
		// `generic/dynamic/garrow.MD2` and `rarrow.MD2` use a compact single-mesh layout that
		// keeps the outer MD2 magic but stores a shorter mesh node and interleaved vertex records.
		if ( streamLength < 0x80 || streamLength > 0x10000 )
			return false;

		reader.BaseStream.Seek( 0x44, SeekOrigin.Begin );
		if ( reader.ReadUInt16() != 1 )
			return false;

		reader.BaseStream.Seek( 0x70, SeekOrigin.Begin );
		uint nodeOffset = SwapUInt16Words( reader.ReadUInt32() );
		const int NodeSize = 0x8c;
		if ( nodeOffset == 0 || nodeOffset + NodeSize > streamLength )
			return false;

		reader.BaseStream.Seek( nodeOffset + 0x88, SeekOrigin.Begin );
		if ( reader.ReadUInt32() != nodeOffset )
			return false;

		reader.BaseStream.Seek( nodeOffset, SeekOrigin.Begin );
		_ = reader.ReadUInt32(); // flags
		uint parentOffset = reader.ReadUInt32();
		uint siblingOffset = reader.ReadUInt32();
		uint childOffset = reader.ReadUInt32();
		uint packedCounts = reader.ReadUInt32();
		ushort vertexCount = (ushort)(packedCounts & 0xffff);
		ushort faceCount = (ushort)(packedCounts >> 16);
		uint vertexOffset = reader.ReadUInt32();
		uint faceOffset = reader.ReadUInt32();

		if ( vertexCount == 0 || faceCount == 0 )
			return false;

		const int VertexStride = 32;
		const int FaceStride = 24;
		if ( vertexOffset >= streamLength || faceOffset <= vertexOffset )
			return false;
		if ( vertexOffset + (long)vertexCount * VertexStride > streamLength )
			return false;
		if ( faceOffset + (long)faceCount * FaceStride > streamLength )
			return false;

		var ma = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var mb = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var mc = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var md = new Vector4( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
		var transformMatrix = new Matrix4x4(
			ma.X, ma.Y, ma.Z, ma.W,
			mb.X, mb.Y, mb.Z, mb.W,
			mc.X, mc.Y, mc.Z, mc.W,
			md.X, md.Y, md.Z, md.W );
		if ( !IsFiniteMatrix( transformMatrix ) )
			return false;

		reader.BaseStream.Seek( nodeOffset + 0x7c, SeekOrigin.Begin );
		uint nameOffset = reader.ReadUInt32();
		if ( !TryReadNodeName( reader, streamLength, nameOffset, out string meshName ) )
			return false;

		var sourcePositions = new Vector3[vertexCount];
		var sourceNormals = new Vector3[vertexCount];
		var sourceUvs = new Vector2[vertexCount];
		reader.BaseStream.Seek( vertexOffset, SeekOrigin.Begin );
		for ( int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++ )
		{
			sourcePositions[vertexIndex] = new Vector3( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
			sourceNormals[vertexIndex] = new Vector3( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
			sourceUvs[vertexIndex] = new Vector2( reader.ReadSingle(), reader.ReadSingle() );
		}

		var faceMaterialOffsets = new uint[faceCount];
		var faceSourceIndices = new ushort[faceCount * 3];
		var firstFaceByMaterial = new Dictionary<uint, int>();
		var lastFaceByMaterial = new Dictionary<uint, int>();

		reader.BaseStream.Seek( faceOffset, SeekOrigin.Begin );
		for ( int faceIndex = 0; faceIndex < faceCount; faceIndex++ )
		{
			_ = reader.ReadUInt16(); // face flags / adjacency marker
			ushort ia = reader.ReadUInt16();
			ushort ib = reader.ReadUInt16();
			ushort ic = reader.ReadUInt16();
			_ = reader.ReadSingle();
			_ = reader.ReadSingle();
			_ = reader.ReadSingle();
			uint materialOffset = reader.ReadUInt32();

			if ( ia >= vertexCount || ib >= vertexCount || ic >= vertexCount )
				return false;

			faceSourceIndices[faceIndex * 3] = ia;
			faceSourceIndices[faceIndex * 3 + 1] = ib;
			faceSourceIndices[faceIndex * 3 + 2] = ic;
			faceMaterialOffsets[faceIndex] = materialOffset;

			if ( !firstFaceByMaterial.ContainsKey( materialOffset ) )
				firstFaceByMaterial[materialOffset] = faceIndex;
			lastFaceByMaterial[materialOffset] = faceIndex;
		}

		var orderedMaterialOffsets = new List<uint>( firstFaceByMaterial.Keys );
		orderedMaterialOffsets.Sort();

		var materials = new MaterialData[orderedMaterialOffsets.Count];
		var materialIndexByOffset = new Dictionary<uint, int>();
		for ( int materialIndex = 0; materialIndex < orderedMaterialOffsets.Count; materialIndex++ )
		{
			uint materialOffset = orderedMaterialOffsets[materialIndex];
			if ( materialOffset + 12 > streamLength )
				return false;

			reader.BaseStream.Seek( materialOffset, SeekOrigin.Begin );
			uint flags = reader.ReadUInt32();
			uint pad = reader.ReadUInt32();
			uint textureNameOffset = reader.ReadUInt32();

			string textureName = string.Empty;
			if ( TryReadNodeName( reader, streamLength, textureNameOffset, out string rawTextureName ) )
				textureName = Path.GetFileNameWithoutExtension( rawTextureName );
			else if ( textureNameOffset + 5 <= streamLength )
			{
				reader.BaseStream.Seek( textureNameOffset, SeekOrigin.Begin );
				uint embeddedFlags = reader.ReadUInt32();
				if ( TryReadNodeName( reader, streamLength, textureNameOffset + 4, out rawTextureName ) )
				{
					textureName = Path.GetFileNameWithoutExtension( rawTextureName );
					if ( flags == 0 )
						flags = embeddedFlags;
				}
			}

			materials[materialIndex] = new MaterialData
			{
				FrameOffset = textureNameOffset,
				a = 0,
				b = 0,
				StartIndex = (ushort)firstFaceByMaterial[materialOffset],
				EndIndex = (ushort)lastFaceByMaterial[materialOffset],
				Pad = pad,
				Name = textureName,
				Flags = flags,
			};
			materialIndexByOffset[materialOffset] = materialIndex;
		}

		var vertices = new List<Vertex>( faceCount * 3 );
		var texCoords = new List<Vector2>( faceCount * 3 );
		var normals = new List<Vector3>( faceCount * 3 );
		var indices = new uint[faceCount * 3];

		for ( int faceIndex = 0; faceIndex < faceCount; faceIndex++ )
		{
			int materialIndex = materialIndexByOffset[faceMaterialOffsets[faceIndex]];
			for ( int corner = 0; corner < 3; corner++ )
			{
				ushort sourceIndex = faceSourceIndices[faceIndex * 3 + corner];
				vertices.Add( new Vertex
				{
					Position = sourcePositions[sourceIndex],
					TextureIndex = (uint)materialIndex,
				} );
				texCoords.Add( sourceUvs[sourceIndex] );
				normals.Add( sourceNormals[sourceIndex] );
				indices[faceIndex * 3 + corner] = (uint)(vertices.Count - 1);
			}
		}

		Meshes = new List<Mesh>
		{
			new Mesh
			{
				Name = meshName,
				VertCnt = (uint)materials.Length,
				UvOffset = vertexOffset,
				VertexOffset = vertexOffset,
				MaterialOffset = orderedMaterialOffsets.Count > 0 ? orderedMaterialOffsets[0] : 0,
				FaceOffset = faceOffset,
				FaceCount = faceCount,
				VertexCount = (uint)vertices.Count,
				VertexOrderLen = (uint)vertices.Count,
				VertexOrderOffset = 0,
				Vertices = vertices.ToArray(),
				Indices = indices,
				TexCoords = texCoords.ToArray(),
				TransformMatrix = transformMatrix,
				Materials = materials,
				Normals = normals.ToArray(),
				ParentIndex = -1,
			}
		};

		HierarchyNodes = new[]
		{
			new HierarchyNodeInfo
			{
				Index = 0,
				Offset = nodeOffset,
				Name = meshName,
				ParentIndex = parentOffset != 0 ? 0 : -1,
				VisibleMeshIndex = 0,
			}
		};

		Log?.Info( $"Loaded compact dynamic-arrow MD2 variant '{meshName}' with {vertexCount} source vertices and {faceCount} faces." );
		return true;
	}

	protected override void ReadFromStream( Stream stream )
	{
		CompactAnimation = null;
		UnknownConstructAnimation = null;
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
				if ( TryReadDynamicArrowVariant( reader, stream.Length ) )
					return;
				throw new InvalidDataException( $"Mesh table offset {meshPtrProbe} is outside the file." );
			}

			long meshTableBytes = (long)meshCntProbe * 160;
			if ( meshPtrProbe + meshTableBytes > stream.Length )
			{
				if ( TryReadDynamicArrowVariant( reader, stream.Length ) )
					return;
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

			TextureSequences.Clear();
			for ( int i = 0; i < frameData.Count; i++ )
			{
				var frame = frameData[i];
				if ( frame.Value != 1 || frame.willBe1 < 2 || frame.FrameNameOff < textureNameTableOffset ||
					frame.FrameNameOff + 20L * frame.willBe1 > frameListOffset ) continue;
				reader.BaseStream.Position = frame.FrameNameOff;
				var sequence = new string[frame.willBe1];
				for ( int j = 0; j < sequence.Length; j++ )
					sequence[j] = Path.GetFileNameWithoutExtension( Encoding.ASCII.GetString( reader.ReadBytes( 20 ) ).TrimEnd( '\0' ).Trim() );
				TextureSequences[i] = sequence;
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
					if ( c != '\0' ) name += c;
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

					for ( int materialIndex = 0; materialIndex < materials.Count; materialIndex++ )
					{
						var material = materials[materialIndex];
						material.Name = string.Empty;
						material.Flags = 0;

						// A null frame is an untextured slot. Preserve its vertex range.
						if ( material.FrameOffset == 0 ) continue;
						if ( TryResolveMaterialFrameIndex( material.FrameOffset, textureListOffset, frameData.Count, out int frameIndex ) )
						{
							var frame = frameData[frameIndex];
							if ( frame.FrameNameOff + 20 <= stream.Length )
							{
								reader.BaseStream.Seek( frame.FrameNameOff, SeekOrigin.Begin );
								var texName = Encoding.ASCII.GetString( reader.ReadBytes( 20 ) ).TrimEnd( '\0' ).Trim();
								material.Name = Path.GetFileNameWithoutExtension( texName );
							}

							if ( material.FrameOffset + 4 <= stream.Length )
							{
								reader.BaseStream.Seek( material.FrameOffset, SeekOrigin.Begin );
								material.Flags = reader.ReadUInt32();
							}
						}
						else
						{
							Log?.Warning(
								$"MD2 mesh '{name}' material {materialIndex} has unresolved frame offset 0x{material.FrameOffset:X}; leaving texture name blank." );
						}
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
			BindNodeRoutes( reader, parsedNodes, Meshes );
			BindHelperRoutes( reader, parsedNodes, Meshes );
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

				// Preserve the native source-index mapping used by compact vertex tracks.
				mesh.VertexOrder = vertexOrder;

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
				// Interior transform nodes carry the local frame of their subtree.
				// Only boundary helpers can represent an external placement or attachment.
				bool internalFrame = parsedNodes.TryGetValue( parentNode.ParentOffset, out var ancestor )
					&& ancestor.VisibleMeshIndex < 0;
				var helperMatrix = internalFrame
					? parentNode.TransformMatrix
					: ResolveHiddenHelperMatrix( collapsedTransform, parentNode.TransformMatrix, parentNode.Name );
				collapsedTransform *= helperMatrix;
				node.HelperFrame *= helperMatrix;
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
				PositionBasis = parsedNodes.TryGetValue( node.ParentOffset, out var parent ) && parent.IsAxisConversion
					? parent.TransformMatrix : Matrix4x4.Identity,
				HelperFrame = node.HelperFrame,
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
		string name = string.Empty;
		_ = TryReadNodeName( reader, streamLength, nameOffset, out name );

		int relationHits = 0;
		if ( parentOffset != 0 && IsLinkedToKnownNode( parentOffset, knownNodes ) )
			relationHits++;
		if ( siblingOffset != 0 && IsLinkedToKnownNode( siblingOffset, knownNodes ) )
			relationHits++;
		if ( childOffset != 0 && IsLinkedToKnownNode( childOffset, knownNodes ) )
			relationHits++;
		if ( relationHits == 0 && flags != 0x200 )
			return false;

		// Root axis-conversion helpers map authored Z-up coordinates to Y-up.
		// Their translation is the export pivot. Keep the basis for both the
		// bind pose and absolute child keys, leaving placement to the instance.
		bool axisConversion = flags == 0x200 && parentOffset == 0 &&
			System.Numerics.Vector3.DistanceSquared( System.Numerics.Vector3.TransformNormal( System.Numerics.Vector3.UnitZ, transformMatrix ), System.Numerics.Vector3.UnitY ) < 1e-8f &&
			System.Numerics.Vector3.DistanceSquared( System.Numerics.Vector3.TransformNormal( System.Numerics.Vector3.UnitY, transformMatrix ), -System.Numerics.Vector3.UnitZ ) < 1e-8f;
		if ( axisConversion ) transformMatrix.Translation = System.Numerics.Vector3.Zero;

		helperNode = new ParsedNode
		{
			IsAxisConversion = axisConversion,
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

	private static Matrix4x4 ResolveHiddenHelperMatrix( Matrix4x4 visibleTransform, Matrix4x4 helperTransform, string helperName )
	{
		if ( ShouldCollapseHelperBasisOnly( visibleTransform, helperTransform, helperName ) )
		{
			helperTransform.M41 = 0f;
			helperTransform.M42 = 0f;
			helperTransform.M43 = 0f;
		}

		return helperTransform;
	}

	private static bool ShouldCollapseHelperBasisOnly( Matrix4x4 visibleTransform, Matrix4x4 helperTransform, string helperName )
	{
		bool nameSuggestsAttachmentDummy =
			!string.IsNullOrWhiteSpace( helperName ) &&
			helperName.Contains( "dummy", StringComparison.OrdinalIgnoreCase ) ||
			!string.IsNullOrWhiteSpace( helperName ) &&
			helperName.Contains( "sound", StringComparison.OrdinalIgnoreCase ) ||
			!string.IsNullOrWhiteSpace( helperName ) &&
			helperName.Contains( "emitt", StringComparison.OrdinalIgnoreCase );

		var helperTranslation = new Vector3( helperTransform.M41, helperTransform.M42, helperTransform.M43 );
		if ( helperTranslation.Length < 128f )
			return false;

		var visibleTranslation = new Vector3( visibleTransform.M41, visibleTransform.M42, visibleTransform.M43 );
		bool suspiciousSceneScaleDelta =
			helperTranslation.Length >= 256f &&
			visibleTranslation.Length <= 128f;
		return nameSuggestsAttachmentDummy || suspiciousSceneScaleDelta;
	}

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
