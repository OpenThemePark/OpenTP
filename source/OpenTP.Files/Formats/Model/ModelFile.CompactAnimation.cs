using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace OpenTP;

public partial class ModelFile
{
	public sealed record CompactTextureTrack( int Slot, ushort[] Ticks, ushort[] Frames )
	{
		public int Sample( int tick )
		{
			int index = Array.BinarySearch( Ticks, (ushort)Math.Clamp( tick, 0, ushort.MaxValue ) );
			return Frames[index >= 0 ? index : Math.Max( 0, ~index - 1 )];
		}
	}

	// MD2 header +0x98 -> clip. +0x18 counts eight-byte texture
	// descriptors at +0x30, each pointing to (tick, frame) ushort pairs.
	private static CompactTextureTrack[] ReadTextureTracks( BinaryReader reader, uint block )
	{
		long length = reader.BaseStream.Length;
		if ( !IsValidRange( block, 0x34, length ) ) return Array.Empty<CompactTextureTrack>();
		int count = ReadUInt16At( reader, block + 0x18 );
		uint table = ReadUInt32At( reader, block + 0x30 );
		if ( count == 0 || table == 0 || table + 8L * count > block ) return Array.Empty<CompactTextureTrack>();
		var tracks = new List<CompactTextureTrack>();
		for ( int i = 0; i < count; i++ )
		{
			uint descriptor = table + (uint)i * 8;
			int slot = ReadUInt16At( reader, descriptor );
			int keys = ReadUInt16At( reader, descriptor + 2 );
			uint offset = ReadUInt32At( reader, descriptor + 4 );
			if ( keys == 0 || offset == 0 || offset + 4L * keys > table ) continue;
			var ticks = new ushort[keys];
			var frames = new ushort[keys];
			reader.BaseStream.Position = offset;
			bool ordered = true;
			for ( int k = 0; k < keys; k++ )
			{
				ticks[k] = reader.ReadUInt16();
				frames[k] = reader.ReadUInt16();
				if ( k > 0 && ticks[k] <= ticks[k - 1] ) ordered = false;
			}
			if ( ordered ) tracks.Add( new CompactTextureTrack( slot, ticks, frames ) );
		}
		return tracks.ToArray();
	}

	public sealed class CompactAnimationData
	{
		public CompactTextureTrack[] TextureTracks { get; internal set; } = Array.Empty<CompactTextureTrack>();
		public int DurationTicks { get; internal set; }
		/// <summary>The clip has no tracks; it only lasts.</summary>
		public bool IsHold { get; init; }
		public int AnimationBlockOffset { get; init; }
		public int SecondaryBlockOffset { get; init; }
		public int DescriptorOffset { get; init; }
		public int FrameCount { get; init; }
		public int FrameDurationMs { get; init; }
		public int PlaybackScale16_16 { get; init; }
		public int SegmentCount { get; init; }
		public int TotalAffectedVertices { get; init; }
		public int SegmentTableOffset { get; init; }
		public int PayloadTableOffset { get; init; }
		public int ScalarTableOffset { get; init; }
		public RangeData[] Segments { get; init; } = Array.Empty<RangeData>();
		public Vector2[] Payload { get; init; } = Array.Empty<Vector2>();
		public ushort[] Scalars { get; init; } = Array.Empty<ushort>();
		public CompactPlaybackData? Playback { get; init; }
		public CompactTransformPlaybackData? TransformPlayback { get; init; }
		public int[] UnkeyedNodes { get; init; } = Array.Empty<int>();
		/// <summary>
		/// Nodes hidden while this clip is the node's current one: clip header count +0x1a,
		/// list +0x38. Game.exe sets their flag 0x10 when the clip starts (004defa0) and
		/// clears it, with that of every node the clip animates, when another replaces it
		/// (004de800).
		/// </summary>
		public int[] HiddenNodes { get; init; } = Array.Empty<int>();
		/// <summary>Every node a track of this clip names.</summary>
		public int[] TargetNodes { get; init; } = Array.Empty<int>();
		public CompactPositionTrack[] PositionTracks { get; init; } = Array.Empty<CompactPositionTrack>();
		public CompactVertexAnimationTrack[] VertexAnimationTracks { get; init; } = Array.Empty<CompactVertexAnimationTrack>();
		public CompactPathTrack[] PathTracks { get; init; } = Array.Empty<CompactPathTrack>();
		public CompactVisibilityTrack[] VisibilityTracks { get; init; } = Array.Empty<CompactVisibilityTrack>();
		public CompactUvTrack[] UvTracks { get; init; } = Array.Empty<CompactUvTrack>();
	}

	public sealed class CompactVertexAnimationTrack
	{
		public int TrackIndex { get; init; }
		public int SourceTargetMeshIndex { get; init; }
		public int NativeFlags { get; init; }
		public int DeformingVertexCount { get; init; }
		public byte[] PayloadBytes { get; init; } = Array.Empty<byte>();
		public System.Numerics.Vector3 CoordinateOffset { get; init; }
		public System.Numerics.Vector3 CoordinateScale { get; init; }
		public ushort[] BaseIndices { get; init; } = Array.Empty<ushort>();
		public System.Numerics.Vector3[] BasePositions { get; init; } = Array.Empty<System.Numerics.Vector3>();
		public CompactVertexAnimationBlock[] DeformingBlocks { get; init; } = Array.Empty<CompactVertexAnimationBlock>();

		public System.Numerics.Vector3[] SampleDeformingBlock( int blockIndex, int frameIndex, float interpolation )
		{
			var block = DeformingBlocks[blockIndex];
			if ( frameIndex < 0 || frameIndex + 1 >= block.PackedFrames.Length )
				throw new ArgumentOutOfRangeException( nameof( frameIndex ) );

			var positions = new System.Numerics.Vector3[block.VertexIndices.Length];
			float remaining = 1.0f - interpolation;
			for ( int i = 0; i < positions.Length; i++ )
			{
				var first = DecodePackedPosition( block.PackedFrames[frameIndex][i] );
				var second = DecodePackedPosition( block.PackedFrames[frameIndex + 1][i] );
				positions[i] = first * remaining + second * interpolation;
			}

			return positions;
		}

		/// <summary>Samples the native descriptor using its adjacent ushort key times.</summary>
		public System.Numerics.Vector3[] SampleDeformingBlockAtTime( int blockIndex, float time )
		{
			var block = DeformingBlocks[blockIndex];
			var times = block.FrameTimes;
			if ( times.Length < 2 )
				throw new InvalidDataException( "Compact vertex animation requires at least two key times." );
			if ( !float.IsFinite( time ) || time < times[0] || time > times[^1] )
				throw new ArgumentOutOfRangeException( nameof( time ) );

			int frameIndex = 0;
			while ( frameIndex < times.Length - 2 && times[frameIndex + 1] < time )
				frameIndex++;

			float firstTime = times[frameIndex];
			float nextTime = times[frameIndex + 1];
			float interpolation = ( time - firstTime ) / ( nextTime - firstTime );
			return SampleDeformingBlock( blockIndex, frameIndex, interpolation );
		}

		private System.Numerics.Vector3 DecodePackedPosition( int packed )
			=> DecodePosition( packed, CoordinateOffset, CoordinateScale );

		internal static System.Numerics.Vector3 DecodePosition( int packed, System.Numerics.Vector3 offset, System.Numerics.Vector3 scale )
		{
			static int SignExtend10( int value ) => (value << 22) >> 22;
			int x = SignExtend10( packed );
			int y = SignExtend10( packed >> 10 );
			int z = SignExtend10( packed >> 20 );
			return new System.Numerics.Vector3(
				offset.X + x * scale.X,
				offset.Y + y * scale.Y,
				offset.Z + z * scale.Z );
		}
	}

	public sealed class CompactVertexAnimationBlock
	{
		public ushort[] VertexIndices { get; init; } = Array.Empty<ushort>();
		public ushort[] FrameTimes { get; init; } = Array.Empty<ushort>();
		public int[][] PackedFrames { get; init; } = Array.Empty<int[]>();
	}

	public sealed class CompactPlaybackData
	{
		public int[] AffectedVertexIndices { get; init; } = Array.Empty<int>();
		public System.Numerics.Vector3[] TargetPositions { get; init; } = Array.Empty<System.Numerics.Vector3>();
		public float[] FrameWeights { get; init; } = Array.Empty<float>();
	}

	public sealed class CompactTransformPlaybackData
	{
		public CompactTransformTrack[] Tracks { get; init; } = Array.Empty<CompactTransformTrack>();
	}

	public sealed class CompactTransformTrack
	{
		public int TrackIndex { get; init; }
		public int SourceTargetMeshIndex { get; init; }
		public int TargetMeshIndex { get; init; }
		public int FallbackTargetMeshIndex { get; init; }
		public int StartTimeMs { get; init; }
		public int EndTimeMs { get; init; }
		public CompactRotationKeyframe[] RotationKeyframes { get; init; } = Array.Empty<CompactRotationKeyframe>();
		public CompactScaleKeyframe[] ScaleKeyframes { get; init; } = Array.Empty<CompactScaleKeyframe>();

		public System.Numerics.Vector3 SampleScale( float tick )
		{
			var keys = ScaleKeyframes;
			if ( keys.Length == 0 ) return System.Numerics.Vector3.One;
			if ( tick <= keys[0].Tick ) return keys[0].Scale;
			for ( int i = 1; i < keys.Length; i++ )
			{
				if ( tick > keys[i].Tick ) continue;
				var a = keys[i - 1];
				var b = keys[i];
				return System.Numerics.Vector3.Lerp( a.Scale, b.Scale, (tick - a.Tick) / (b.Tick - a.Tick) );
			}
			return keys[^1].Scale;
		}
	}

	public readonly record struct CompactScaleKeyframe( int Tick, System.Numerics.Vector3 Scale );
	public readonly record struct CompactRotationKeyframe( int TimeMs, Quaternion Rotation );
	public readonly record struct RangeData( ushort StartVertex, ushort VertexCount );

	private bool TryReadCompactAnimation( BinaryReader reader )
	{
		bool decoded = TryReadCompactGeometry( reader );
		if ( reader.BaseStream.Length < 0x9c ) return decoded;
		uint block = ReadUInt32At( reader, 0x98 );
		if ( block == 0 || !IsValidRange( block, 0x34, reader.BaseStream.Length ) ) return decoded;
		var tracks = ReadTextureTracks( reader, block );
		uint duration = ReadUInt32At( reader, block + 8 );
		if ( duration == 0 || duration > int.MaxValue ) return decoded;
		if ( tracks.Length == 0 )
		{
			// A clip may carry neither geometry nor texture keys, such as
			// JunsprayI1: the script plays it to wait while the pose is kept.
			if ( CompactAnimation == null && ReadUInt32At( reader, block + 0x2c ) == 0 && ReadUInt16At( reader, block + 0x18 ) == 0 )
			{
				CompactAnimation = new CompactAnimationData { AnimationBlockOffset = (int)block,
					FrameCount = (int)ReadUInt32At( reader, block ), FrameDurationMs = (int)duration,
					DurationTicks = (int)duration, IsHold = true };
				TextureAnimationTiming = null;
				return true;
			}
			// 004df220 / 004decb0 use section bounds (+4, +8). Preserve
			// zero-based geometry sections even without a texture sequence.
			if ( CompactAnimation != null && ReadUInt32At( reader, block + 4 ) == 0 )
				CompactAnimation.DurationTicks = (int)duration;
			return decoded;
		}
		if ( CompactAnimation == null )
		{
			// Texture-only clips have no secondary geometry block.
			if ( ReadUInt32At( reader, block + 0x2c ) != 0 ) return decoded;
			CompactAnimation = new CompactAnimationData { AnimationBlockOffset = (int)block,
				FrameCount = (int)ReadUInt32At( reader, block ), FrameDurationMs = (int)duration };
			TextureAnimationTiming = null;
		}
		CompactAnimation.TextureTracks = tracks;
		CompactAnimation.DurationTicks = (int)duration;
		return true;
	}

	private bool TryReadCompactGeometry( BinaryReader reader )
	{
		try
		{
			var stream = reader.BaseStream;
			long length = stream.Length;

			uint animationBlockOffset = ReadUInt32At( reader, 0x98 );
			if ( !IsValidOffset( animationBlockOffset, length ) )
				return false;

			uint secondaryBlockOffset = ReadUInt32At( reader, animationBlockOffset + 0x2c );
			if ( !IsValidOffset( secondaryBlockOffset, length ) )
				return false;

			int frameCount = checked( (int)ReadUInt32At( reader, animationBlockOffset ) );
		int frameDurationRaw = checked( (int)ReadUInt32At( reader, animationBlockOffset + 0x08 ) );
		
		// Convert ticks (1/30s per tick) to milliseconds; divide by 2 to double speed
		int frameDurationMs = (int)(frameDurationRaw * 500 / 30 / 2);

		// Save timing now; cleared below if we successfully decode morph/transform.
		if ( frameCount > 0 && frameDurationRaw > 0 )
			TextureAnimationTiming = new UnknownAnimationTiming { FrameCount = frameCount, FrameDurationMs = frameDurationMs };

		uint descriptorOffset = ReadUInt32At( reader, secondaryBlockOffset + 0x2c );
		// In a UV track record the same field is the UV descriptor, not a morph one.
		if ( IsValidOffset( descriptorOffset, length ) && (ReadUInt32At( reader, secondaryBlockOffset + 4 ) & 0x10000) == 0 )
		{
			bool ok = TryReadMorphCompactAnimation( reader, length, animationBlockOffset, secondaryBlockOffset, descriptorOffset, frameCount, frameDurationMs );
			// +0x2c can coexist with packed vertex tracks at +0x28. A
			// descriptor alone does not guarantee a playable morph.
			if ( ok && CompactAnimation?.Playback == null && (ReadUInt32At( reader, secondaryBlockOffset + 4 ) & 0x1000) != 0 )
				TryReadTransformCompactAnimation( reader, length, animationBlockOffset, secondaryBlockOffset, frameCount, frameDurationMs );
			if ( ok ) TextureAnimationTiming = null;
			return ok;
		}

		{
			bool ok = TryReadTransformCompactAnimation( reader, length, animationBlockOffset, secondaryBlockOffset, frameCount, frameDurationMs );
			if ( ok ) TextureAnimationTiming = null;
			if ( !ok )
			{
				ok = TryReadUnknownConstructAnimation( reader, length, animationBlockOffset, secondaryBlockOffset, frameCount, frameDurationMs );
				if ( ok ) TextureAnimationTiming = null;
			}
			// If neither morph nor transform decoded but we have valid frame timing,
			// treat as a texture-swap M-file — return true so ReadFromStream doesn't throw.
			return ok || TextureAnimationTiming != null;
		}
	}
	catch
	{
		CompactAnimation = null;
		UnknownConstructAnimation = null;
		TextureAnimationTiming = null;
		return false;
	}
	}

	private static int[] ReadHiddenNodes( BinaryReader reader, long length, uint clip )
	{
		if ( clip + 0x3c > length ) return Array.Empty<int>();
		int count = ReadUInt16At( reader, clip + 0x1a );
		uint offset = ReadUInt32At( reader, clip + 0x38 );
		if ( count == 0 || offset == 0 || !IsValidRange( offset, count * 2, length ) ) return Array.Empty<int>();
		var nodes = new int[count];
		for ( int i = 0; i < count; i++ )
			nodes[i] = ReadUInt16At( reader, offset + (uint)(i * 2) );
		return nodes;
	}

	private bool TryReadMorphCompactAnimation( BinaryReader reader, long length, uint animationBlockOffset,
		uint secondaryBlockOffset, uint descriptorOffset, int frameCount, int frameDurationMs )
	{
		var stream = reader.BaseStream;
		int playbackScale = checked( (int)ReadUInt32At( reader, secondaryBlockOffset + 0x04 ) );

		int segmentCount = checked( (int)ReadUInt32At( reader, descriptorOffset ) );
		int segmentTableOffset = checked( (int)ReadUInt32At( reader, descriptorOffset + 0x04 ) );
		int totalAffectedVertices = checked( (int)ReadUInt32At( reader, descriptorOffset + 0x08 ) );
		int scalarTableOffset = checked( (int)ReadUInt32At( reader, descriptorOffset + 0x0c ) );
		int payloadTableOffset = checked( (int)ReadUInt32At( reader, descriptorOffset + 0x10 ) );

		if ( frameCount <= 0 || segmentCount <= 0 || totalAffectedVertices <= 0 )
			return false;

		if ( !IsValidOffset( (uint)segmentTableOffset, length )
			|| !IsValidOffset( (uint)payloadTableOffset, length )
			|| !IsValidOffset( (uint)scalarTableOffset, length ) )
			return false;

		if ( segmentTableOffset >= payloadTableOffset || payloadTableOffset >= scalarTableOffset || scalarTableOffset >= descriptorOffset )
			return false;

		var segments = new RangeData[segmentCount];
		stream.Seek( segmentTableOffset, SeekOrigin.Begin );
		for ( int i = 0; i < segmentCount; i++ )
			segments[i] = new RangeData( reader.ReadUInt16(), reader.ReadUInt16() );

		int payloadFloatCount = (scalarTableOffset - payloadTableOffset) / sizeof( float );
		if ( payloadFloatCount <= 0 || payloadFloatCount % 2 != 0 )
			return false;

		var payload = new Vector2[payloadFloatCount / 2];
		stream.Seek( payloadTableOffset, SeekOrigin.Begin );
		for ( int i = 0; i < payload.Length; i++ )
			payload[i] = new Vector2( reader.ReadSingle(), reader.ReadSingle() );

		int scalarCount = (int)((descriptorOffset - scalarTableOffset) / sizeof( ushort ));
		if ( scalarCount <= 0 )
			return false;

		var scalars = new ushort[scalarCount];
		stream.Seek( scalarTableOffset, SeekOrigin.Begin );
		for ( int i = 0; i < scalarCount; i++ )
			scalars[i] = reader.ReadUInt16();

		CompactAnimation = new CompactAnimationData
		{
			AnimationBlockOffset = (int)animationBlockOffset,
			SecondaryBlockOffset = (int)secondaryBlockOffset,
			DescriptorOffset = (int)descriptorOffset,
			FrameCount = frameCount,
			FrameDurationMs = frameDurationMs,
			PlaybackScale16_16 = playbackScale,
			SegmentCount = segmentCount,
			TotalAffectedVertices = totalAffectedVertices,
			SegmentTableOffset = segmentTableOffset,
			PayloadTableOffset = payloadTableOffset,
			ScalarTableOffset = scalarTableOffset,
			Segments = segments,
			Payload = payload,
			Scalars = scalars,
			Playback = TryBuildPlaybackData( frameCount, totalAffectedVertices, segments, payload, scalars ),
			HiddenNodes = ReadHiddenNodes( reader, length, animationBlockOffset ),
		};

		return true;
	}

	private bool TryReadTransformCompactAnimation( BinaryReader reader, long length, uint animationBlockOffset,
		uint secondaryBlockOffset, int frameCount, int frameDurationMs )
	{
		int playbackScale = checked( (int)ReadUInt32At( reader, secondaryBlockOffset + 0x04 ) );
		int trackSpan = checked( (int)(animationBlockOffset - secondaryBlockOffset) );
		if ( trackSpan <= 0 || trackSpan % 0x40 != 0 )
			return false;

		int trackCount = trackSpan / 0x40;
		var tracks = new List<CompactTransformTrack>( trackCount );
		var vertexTracks = new List<CompactVertexAnimationTrack>();
		var positions = new List<CompactPositionTrack>();
		var unkeyed = new List<int>();
		var targets = new List<int>();
		var paths = new List<CompactPathTrack>();
		var visibility = new List<CompactVisibilityTrack>();
		var uvs = new List<CompactUvTrack>();
		for ( int i = 0; i < trackCount; i++ )
		{
			uint trackOffset = secondaryBlockOffset + (uint)(i * 0x40);
			int trackIndex = checked( (int)ReadUInt32At( reader, trackOffset ) );
			int nativeFlags = checked( (int)ReadUInt32At( reader, trackOffset + 0x04 ) );
			int endTimeMs = checked( (int)ReadUInt32At( reader, trackOffset + 0x0c ) );
			// +0x10 and +0x12 are separate rotation and scale key counts.
			int keyframeCount = ReadUInt16At( reader, trackOffset + 0x10 );
			int targetMeshIndex = checked( (int)ReadUInt32At( reader, trackOffset + 0x14 ) );
			targets.Add( targetMeshIndex & 0xffff );
			// A node record can carry only the auxiliary +0x30 table,
			// without supplying a new transform or vertex stream.
			if ( nativeFlags == 0x20000 && ReadUInt32At( reader, trackOffset + 0x30 ) != 0 )
				unkeyed.Add( targetMeshIndex & 0xffff );
			if ( (nativeFlags & 0x20000) != 0
				&& ReadVisibilityTrack( reader, length, ReadUInt32At( reader, trackOffset + 0x30 ),
					targetMeshIndex >>> 16, targetMeshIndex & 0xffff ) is {} shown )
				visibility.Add( shown );
			if ( (nativeFlags & 0x10000) != 0
				&& ReadUvTrack( reader, length, ReadUInt32At( reader, trackOffset + 0x2c ), targetMeshIndex & 0xffff ) is {} uv )
				uvs.Add( uv );
			uint positionDescriptor = ReadUInt32At( reader, trackOffset + 0x18 );
			if ( (nativeFlags & 1) != 0 && ReadPositionTrack( reader, length, positionDescriptor, targetMeshIndex & 0xffff ) is {} position )
				positions.Add( position );
			if ( (nativeFlags & 0x201) == 0x200
				&& ReadPathTrack( reader, length, ReadUInt32At( reader, trackOffset + 0x24 ), targetMeshIndex & 0xffff ) is {} route )
				paths.Add( route with { Orient = (nativeFlags & 0x400) != 0, KeepUp = (nativeFlags & 8) != 0 } );
			int rotationOffset = checked( (int)ReadUInt32At( reader, trackOffset + 0x1c ) );
			uint payloadOffset = ReadUInt32At( reader, trackOffset + 0x28 );

			if ( (nativeFlags & 0x1000) != 0 && (nativeFlags & 0x4000) == 0
				&& TryReadCompactVertexAnimationTrack(
					reader, length, trackIndex, targetMeshIndex, nativeFlags, endTimeMs, payloadOffset ) is { } vertexTrack )
				vertexTracks.Add( vertexTrack );

			// FUN_004ddae0 handles the 0x1000 path and then independently processes
			// the 0x8 rotation path; mixed flags such as Water's 0x1018 need both.
			if ( keyframeCount <= 0 || !IsValidOffset( (uint)rotationOffset, length ) )
				continue;

			// UV-only records can have 0xffffffff at +8 (Fan_isleM1/M2).
			// Only rotation tracks use this start field. UVs have their own key times.
			int startTimeMs = checked( (int)ReadUInt32At( reader, trackOffset + 0x08 ) );
			long keyframeBytes = (long)keyframeCount * 20;
			if ( rotationOffset + keyframeBytes > length )
				continue;

			var keyframes = new CompactRotationKeyframe[keyframeCount];
			reader.BaseStream.Seek( rotationOffset, SeekOrigin.Begin );
			for ( int k = 0; k < keyframeCount; k++ )
			{
				uint packedTime = reader.ReadUInt32();
				float x = reader.ReadSingle();
				float y = reader.ReadSingle();
				float z = reader.ReadSingle();
				float w = reader.ReadSingle();
				var rotation = Quaternion.Normalize( new Quaternion( x, y, z, w ) );
				if ( float.IsNaN( rotation.X ) || float.IsNaN( rotation.Y ) || float.IsNaN( rotation.Z ) || float.IsNaN( rotation.W ) )
					return false;
				keyframes[k] = new CompactRotationKeyframe( (int)(packedTime & 0xffff), rotation );
			}

			// Native FUN_004c2080 indexes primary-model node state with the record's +0x14
			// value, not its sequential animation TrackIndex. Use that target when it maps
			// to a base mesh; retain track order only as the existing Godot fallback.
			tracks.Add( new CompactTransformTrack
			{
				TrackIndex = trackIndex,
				SourceTargetMeshIndex = targetMeshIndex,
				TargetMeshIndex = targetMeshIndex,
				FallbackTargetMeshIndex = trackIndex,
				StartTimeMs = startTimeMs,
				EndTimeMs = endTimeMs,
				RotationKeyframes = keyframes,
				ScaleKeyframes = (nativeFlags & 0x80) != 0
					? ReadScaleKeys( reader, length, trackOffset ) : Array.Empty<CompactScaleKeyframe>(),
			} );
		}

		if ( tracks.Count == 0 && vertexTracks.Count == 0 && positions.Count == 0 && paths.Count == 0 && visibility.Count == 0 && uvs.Count == 0 )
			return false;

		CompactAnimation = new CompactAnimationData
		{
			AnimationBlockOffset = (int)animationBlockOffset,
			SecondaryBlockOffset = (int)secondaryBlockOffset,
			DescriptorOffset = 0,
			FrameCount = frameCount,
			FrameDurationMs = frameDurationMs,
			PlaybackScale16_16 = playbackScale,
			SegmentCount = trackCount,
			TransformPlayback = tracks.Count == 0
				? null
				: new CompactTransformPlaybackData { Tracks = tracks.ToArray() },
			UnkeyedNodes = unkeyed.ToArray(),
			HiddenNodes = ReadHiddenNodes( reader, length, animationBlockOffset ),
			TargetNodes = targets.ToArray(),
			PositionTracks = positions.ToArray(),
			PathTracks = paths.ToArray(),
			VisibilityTracks = visibility.ToArray(),
			UvTracks = uvs.ToArray(),
			VertexAnimationTracks = vertexTracks.ToArray(),
		};

		return true;
	}

	// 004de000..004de0a7 interpolates triples at +4, +8, +c of a
	// four-dword key. 004dae20 assigns these lengths to the rotated axes.
	private static CompactScaleKeyframe[] ReadScaleKeys( BinaryReader reader, long length, uint track )
	{
		int count = ReadUInt16At( reader, track + 0x12 );
		uint start = ReadUInt32At( reader, track + 0x20 );
		if ( count == 0 || start == 0 || !IsValidRange( start, count * 16L, length ) )
			return Array.Empty<CompactScaleKeyframe>();

		var keys = new CompactScaleKeyframe[count];
		reader.BaseStream.Position = start;
		for ( int i = 0; i < count; i++ )
		{
			int tick = reader.ReadInt32() & 0xffff;
			var scale = new System.Numerics.Vector3( reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() );
			if ( (i > 0 && tick <= keys[i - 1].Tick) ||
				!float.IsFinite( scale.X ) || !float.IsFinite( scale.Y ) || !float.IsFinite( scale.Z ) )
				return Array.Empty<CompactScaleKeyframe>();
			keys[i] = new( tick, scale );
		}
		return keys;
	}

	public sealed record CompactPositionTrack( int NodeIndex, int[] Times, System.Numerics.Vector3[] Points, bool Cubic )
	{
		public System.Numerics.Vector3 Sample( float tick )
		{
			int j = 0;
			while ( j + 2 < Times.Length && Times[j + 1] <= tick ) j++;
			float t = Math.Clamp( (tick - Times[j]) / (Times[j + 1] - Times[j]), 0f, 1f );
			if ( !Cubic ) return System.Numerics.Vector3.Lerp( Points[j], Points[j + 1], t );
			int k = j * 3;
			float s = 1 - t;
			return s*s*s*Points[k] + 3*s*s*t*Points[k+1] + 3*s*t*t*Points[k+2] + t*t*t*Points[k+3];
		}
	}

	// Descriptor +4 packs the point and key counts. Cubic spans share an endpoint.
	private static CompactPositionTrack? ReadPositionTrack( BinaryReader reader, long length, uint descriptor, int node )
	{
		if ( descriptor == 0 || !IsValidRange( descriptor, 16, length ) ) return null;
		uint kind = ReadUInt32At( reader, descriptor );
		if ( kind is not (18 or 24) ) return null;
		int size = ReadUInt16At( reader, descriptor + 4 );
		int count = ReadUInt16At( reader, descriptor + 6 );
		bool cubic = kind == 18;
		if ( count < 2 || size != (cubic ? 3 * count - 2 : count) ) return null;
		uint xyz = ReadUInt32At( reader, descriptor + 8 ), keys = ReadUInt32At( reader, descriptor + 12 );
		if ( !IsValidRange( xyz, 12L * size, length ) || !IsValidRange( keys, 4L * count, length ) )
			return null;

		var times = new int[count];
		reader.BaseStream.Position = keys;
		for ( int i = 0; i < count; i++ )
		{
			times[i] = reader.ReadInt32();
			if ( times[i] < 0 || (i > 0 && times[i] <= times[i-1]) ) return null;
		}
		var points = new System.Numerics.Vector3[size];
		reader.BaseStream.Position = xyz;
		for ( int i = 0; i < size; i++ )
		{
			float x = reader.ReadSingle(), y = reader.ReadSingle(), z = reader.ReadSingle();
			if ( !float.IsFinite( x ) || !float.IsFinite( y ) || !float.IsFinite( z ) ) return null;
			points[i] = new( x, y, z );
		}
		return new CompactPositionTrack( node, times, points, cubic );
	}

	private static CompactVertexAnimationTrack? TryReadCompactVertexAnimationTrack(
		BinaryReader reader,
		long length,
		int trackIndex,
		int targetMeshIndex,
		int nativeFlags,
		int trackEndTime,
		uint payloadOffset )
	{
		const int HeaderSize = 0x34;
		const int DescriptorSize = 0x14;
		if ( !IsValidRange( payloadOffset, HeaderSize, length ) )
			return null;

		ushort payloadFlags = ReadUInt16At( reader, payloadOffset );
		int descriptorCount = ReadUInt16At( reader, payloadOffset + 0x02 );
		uint descriptorOffset = ReadUInt32At( reader, payloadOffset + 0x0c );
		if ( payloadFlags is not (1 or 3) || descriptorCount < (payloadFlags == 3 ? 3 : 2)
			|| !IsValidRange( descriptorOffset, (long)descriptorCount * DescriptorSize, length ) )
			return null;

		var coordinateOffset = new System.Numerics.Vector3(
			ReadSingleAt( reader, payloadOffset + 0x14 ),
			ReadSingleAt( reader, payloadOffset + 0x18 ),
			ReadSingleAt( reader, payloadOffset + 0x1c ) );
		var coordinateScale = new System.Numerics.Vector3(
			ReadSingleAt( reader, payloadOffset + 0x20 ),
			ReadSingleAt( reader, payloadOffset + 0x24 ),
			ReadSingleAt( reader, payloadOffset + 0x28 ) );
		var deformingBlocks = new List<CompactVertexAnimationBlock>();
		int deformingVertexCount = 0;
		ushort[] baseIndices = Array.Empty<ushort>();
		System.Numerics.Vector3[] basePositions = Array.Empty<System.Numerics.Vector3>();
		for ( int descriptorIndex = 0; descriptorIndex < descriptorCount; descriptorIndex++ )
		{
			uint current = descriptorOffset + (uint)(descriptorIndex * DescriptorSize);
			int vertexCount = ReadUInt16At( reader, current + 0x02 );
			uint vertexIndexOffset = ReadUInt32At( reader, current + 0x04 );
			uint frameTimeOffset = ReadUInt32At( reader, current + 0x08 );
			uint packedFrameOffset = ReadUInt32At( reader, current + 0x0c );
			// Slot zero carries bounds. Flag 2 adds a single-key base slot.
			// Without it the first animated descriptor is already at index 1.
			if ( descriptorIndex == 0 ) continue;
			if ( vertexCount <= 0 || !IsValidRange( vertexIndexOffset, 2L * vertexCount, length ) )
				return null;
			if ( descriptorIndex == 1 && (payloadFlags & 2) != 0 )
			{
				if ( ReadUInt16At( reader, current ) != 1 || !IsValidRange( packedFrameOffset, 4L * vertexCount, length ) )
					return null;
				baseIndices = new ushort[vertexCount];
				basePositions = new System.Numerics.Vector3[vertexCount];
				for ( int k = 0; k < vertexCount; k++ )
				{
					baseIndices[k] = ReadUInt16At( reader, vertexIndexOffset + (uint)(2*k) );
					basePositions[k] = CompactVertexAnimationTrack.DecodePosition(
						unchecked((int)ReadUInt32At( reader, packedFrameOffset + (uint)(4*k) )), coordinateOffset, coordinateScale );
				}
				continue;
			}
			if ( !IsValidRange( frameTimeOffset, 4, length ) ) return null;
			var frameTimes = ReadFrameTimesThroughEnd( reader, frameTimeOffset, trackEndTime, length );
			if ( frameTimes == null || frameTimes.Length < 2
				|| !IsValidRange( packedFrameOffset, (long)vertexCount * frameTimes.Length * sizeof( int ), length ) )
				return null;

			var vertexIndices = new ushort[vertexCount];
			reader.BaseStream.Seek( vertexIndexOffset, SeekOrigin.Begin );
			for ( int i = 0; i < vertexIndices.Length; i++ )
				vertexIndices[i] = reader.ReadUInt16();

			var packedFrames = new int[frameTimes.Length][];
			for ( int frame = 0; frame < packedFrames.Length; frame++ )
			{
				packedFrames[frame] = new int[vertexCount];
				for ( int vertex = 0; vertex < vertexCount; vertex++ )
				{
					uint packedOffset = packedFrameOffset + (uint)((frame * vertexCount + vertex) * sizeof( int ));
					packedFrames[frame][vertex] = unchecked( (int)ReadUInt32At( reader, packedOffset ) );
				}
			}

			deformingBlocks.Add( new CompactVertexAnimationBlock
			{
				VertexIndices = vertexIndices,
				FrameTimes = frameTimes,
				PackedFrames = packedFrames,
			} );
			deformingVertexCount = checked( deformingVertexCount + vertexCount );
		}

		if ( deformingBlocks.Count == 0 )
			return null;

		int tableBytes = checked( descriptorCount * DescriptorSize);
		byte[] payloadBytes = new byte[HeaderSize + tableBytes];
		reader.BaseStream.Seek( payloadOffset, SeekOrigin.Begin );
		if ( reader.Read( payloadBytes, 0, HeaderSize ) != HeaderSize )
			return null;
		reader.BaseStream.Seek( descriptorOffset, SeekOrigin.Begin );
		if ( reader.Read( payloadBytes, HeaderSize, tableBytes ) != tableBytes )
			return null;

		return new CompactVertexAnimationTrack
		{
			TrackIndex = trackIndex,
			SourceTargetMeshIndex = targetMeshIndex,
			NativeFlags = nativeFlags,
			DeformingVertexCount = deformingVertexCount,
			PayloadBytes = payloadBytes,
			CoordinateOffset = coordinateOffset,
			CoordinateScale = coordinateScale,
			BaseIndices = baseIndices,
			BasePositions = basePositions,
			DeformingBlocks = deformingBlocks.ToArray(),
		};
	}

	private static ushort[]? ReadFrameTimesThroughEnd( BinaryReader reader, uint offset, int endTime, long length )
	{
		if ( endTime <= 0 || endTime > ushort.MaxValue )
			return null;

		var times = new List<ushort>();
		ushort previous = 0;
		for ( int i = 0; i < 4096; i++ )
		{
			uint currentOffset = offset + (uint)(i * sizeof( ushort ));
			if ( !IsValidRange( currentOffset, sizeof( ushort ), length ) )
				return null;

			ushort time = ReadUInt16At( reader, currentOffset );
			if ( times.Count > 0 && time <= previous )
				return null;
			times.Add( time );
			if ( time >= endTime )
				return time == endTime ? times.ToArray() : null;
			previous = time;
		}

		return null;
	}

	private static CompactPlaybackData? TryBuildPlaybackData( int frameCount, int totalAffectedVertices,
		RangeData[] segments, Vector2[] payload, ushort[] scalars )
	{
		if ( payload.Length != totalAffectedVertices || scalars.Length != totalAffectedVertices )
			return null;

		var affected = new int[totalAffectedVertices];
		int cursor = 0;
		foreach ( var segment in segments )
		{
			for ( int i = 0; i < segment.VertexCount; i++ )
			{
				if ( cursor >= affected.Length )
					return null;
				affected[cursor++] = segment.StartVertex + i;
			}
		}

		if ( cursor != affected.Length )
			return null;

		var targets = new System.Numerics.Vector3[totalAffectedVertices];
		for ( int i = 0; i < totalAffectedVertices; i++ )
		{
			float x = payload[i].X;
			float y = scalars[i] * 0.1f;
			float z = payload[i].Y - 0.5f;
			targets[i] = new System.Numerics.Vector3( x, y, z );
		}

		var weights = new float[Math.Max( frameCount, 1 )];
		if ( weights.Length == 1 )
		{
			weights[0] = 1f;
		}
		else
		{
			for ( int i = 0; i < weights.Length; i++ )
			{
				float t = i / (float)weights.Length;
				weights[i] = 0.5f - (0.5f * MathF.Cos( t * 2f * MathF.PI ));
			}
		}

		return new CompactPlaybackData
		{
			AffectedVertexIndices = affected,
			TargetPositions = targets,
			FrameWeights = weights,
		};
	}

	private bool TryReadUnknownConstructAnimation(
		BinaryReader reader,
		long length,
		uint animationBlockOffset,
		uint secondaryBlockOffset,
		int frameCount,
		int frameDurationMs )
	{
		int trackSpan = checked( (int)( animationBlockOffset - secondaryBlockOffset ) );
		if ( trackSpan <= 0 || trackSpan % 0x40 != 0 )
			return false;

		int trackCount = trackSpan / 0x40;
		var tracks = new List<UnknownConstructTrack>( trackCount );
		for ( int i = 0; i < trackCount; i++ )
		{
			uint trackOffset = secondaryBlockOffset + (uint)( i * 0x40 );
			int trackIndex = checked( (int)ReadUInt32At( reader, trackOffset ) );
			int startTimeMs = checked( (int)ReadUInt32At( reader, trackOffset + 0x08 ) );
			int endTimeMs = checked( (int)ReadUInt32At( reader, trackOffset + 0x0c ) );
			int targetMeshIndex = checked( (int)ReadUInt32At( reader, trackOffset + 0x14 ) );
			int[] descriptorCandidates =
			{
				checked( (int)ReadUInt32At( reader, trackOffset + 0x18 ) ),
				checked( (int)ReadUInt32At( reader, trackOffset + 0x20 ) ),
				checked( (int)ReadUInt32At( reader, trackOffset + 0x28 ) ),
			};

			System.Numerics.Vector3[]? rawPositions = null;
			int[]? buildStepTicks = null;
			foreach ( int descriptorOffset in descriptorCandidates )
			{
				if ( descriptorOffset <= 0 || descriptorOffset >= length )
					continue;

				rawPositions = TryReadUnknownConstructRawPositions( reader, length, descriptorOffset, new HashSet<int>() );
				buildStepTicks ??= TryReadUnknownConstructStepTicks( reader, length, descriptorOffset, endTimeMs );
				if ( rawPositions != null )
					break;
			}

			if ( rawPositions == null && buildStepTicks == null && targetMeshIndex <= 0 && endTimeMs <= 0 )
				continue;

			tracks.Add( new UnknownConstructTrack
			{
				TrackIndex = trackIndex,
				TargetMeshIndex = targetMeshIndex,
				StartTimeMs = startTimeMs,
				EndTimeMs = endTimeMs,
				RawPositionKeyframes = rawPositions,
				BuildStepTicks = buildStepTicks,
			} );
		}

		if ( tracks.Count == 0 )
			return false;

		UnknownConstructAnimation = new UnknownConstructAnimationData
		{
			FrameCount = frameCount,
			FrameDurationMs = frameDurationMs,
			Tracks = tracks.ToArray(),
		};
		return true;
	}

	private System.Numerics.Vector3[]? TryReadUnknownConstructRawPositions(
		BinaryReader reader,
		long length,
		int descriptorOffset,
		HashSet<int> visited )
	{
		if ( descriptorOffset <= 0 || descriptorOffset >= length || !visited.Add( descriptorOffset ) )
			return null;

		if ( descriptorOffset + 0x10 <= length )
		{
			uint typedCountRaw = ReadUInt32At( reader, (uint)( descriptorOffset + 0x04 ) );
			uint dataOffsetRaw = ReadUInt32At( reader, (uint)( descriptorOffset + 0x08 ) );
			uint nestedOffsetRaw = ReadUInt32At( reader, (uint)( descriptorOffset + 0x0c ) );
			int type = (int)( ( typedCountRaw >> 16 ) & 0xffff );
			int count = (int)( typedCountRaw & 0xffff );
			int dataOffset = dataOffsetRaw <= int.MaxValue ? (int)dataOffsetRaw : -1;
			int nestedOffset = nestedOffsetRaw <= int.MaxValue ? (int)nestedOffsetRaw : -1;

			if ( type == 4 && count > 0 && dataOffset > 0 && dataOffset + (long)count * 12 <= length )
			{
				var positions = new System.Numerics.Vector3[count];
				reader.BaseStream.Seek( dataOffset, SeekOrigin.Begin );
				for ( int i = 0; i < count; i++ )
				{
					float x = reader.ReadSingle();
					float y = reader.ReadSingle();
					float z = reader.ReadSingle();
					if ( !float.IsFinite( x ) || !float.IsFinite( y ) || !float.IsFinite( z ) )
						return null;
					positions[i] = new System.Numerics.Vector3( x, y, z );
				}

				return positions;
			}

			if ( nestedOffset > 0 && nestedOffset < length )
			{
				var nested = TryReadUnknownConstructRawPositions( reader, length, nestedOffset, visited );
				if ( nested != null )
					return nested;
			}
		}

		for ( int rel = 0; rel < 0x40 && descriptorOffset + rel + 4 <= length; rel += 4 )
		{
			uint candidateRaw = ReadUInt32At( reader, (uint)( descriptorOffset + rel ) );
			if ( candidateRaw > int.MaxValue )
				continue;
			int candidate = (int)candidateRaw;
			if ( candidate <= 0 || candidate >= length )
				continue;

			var nested = TryReadUnknownConstructRawPositions( reader, length, candidate, visited );
			if ( nested != null )
				return nested;
		}

		return null;
	}

	private int[]? TryReadUnknownConstructStepTicks(
		BinaryReader reader,
		long length,
		int descriptorOffset,
		int trackEndTick )
		=> TryReadUnknownConstructStepTicks( reader, length, descriptorOffset, trackEndTick, new HashSet<int>() );

	private int[]? TryReadUnknownConstructStepTicks(
		BinaryReader reader,
		long length,
		int descriptorOffset,
		int trackEndTick,
		HashSet<int> visited )
	{
		if ( descriptorOffset <= 0 || descriptorOffset + 0x10 > length || !visited.Add( descriptorOffset ) )
			return null;

		int tableOffset = descriptorOffset;
		uint typedCountRaw = ReadUInt32At( reader, (uint)descriptorOffset );
		int type = (int)( ( typedCountRaw >> 16 ) & 0xffff );
		int count = (int)( typedCountRaw & 0xffff );
		if ( type == 8 && count == 1 )
		{
			uint nestedTableRaw = ReadUInt32At( reader, (uint)( descriptorOffset + 0x0c ) );
			if ( nestedTableRaw > 0 && nestedTableRaw < length )
				tableOffset = (int)nestedTableRaw;
		}

		var steps = new SortedSet<int>();
		for ( int entryOffset = tableOffset; entryOffset + 0x14 <= length; entryOffset += 0x14 )
		{
			uint entryTypedRaw = ReadUInt32At( reader, (uint)entryOffset );
			int entryType = (int)( ( entryTypedRaw >> 16 ) & 0xffff );
			int entryCount = (int)( entryTypedRaw & 0xffff );
			uint startRaw = ReadUInt32At( reader, (uint)( entryOffset + 0x04 ) );
			uint midRaw = ReadUInt32At( reader, (uint)( entryOffset + 0x08 ) );
			uint endRaw = ReadUInt32At( reader, (uint)( entryOffset + 0x0c ) );
			uint zeroRaw = ReadUInt32At( reader, (uint)( entryOffset + 0x10 ) );
			if ( entryType <= 0 || entryType > 12 || entryCount <= 0 || zeroRaw != 0 )
				break;
			if ( startRaw <= 0 || startRaw >= length || midRaw < startRaw || endRaw < midRaw || endRaw > length )
				break;

			reader.BaseStream.Seek( startRaw, SeekOrigin.Begin );
			for ( long cursor = startRaw; cursor + 2 <= endRaw; cursor += 2 )
			{
				int value = reader.ReadUInt16();
				if ( value < 0 || value > trackEndTick )
					continue;
				steps.Add( value );
			}
		}

		if ( steps.Count < 2 )
		{
			for ( int rel = 0; rel < 0x40 && descriptorOffset + rel + 4 <= length; rel += 4 )
			{
				uint candidateRaw = ReadUInt32At( reader, (uint)( descriptorOffset + rel ) );
				if ( candidateRaw <= 0 || candidateRaw > int.MaxValue || candidateRaw >= length )
					continue;

				var nested = TryReadUnknownConstructStepTicks( reader, length, (int)candidateRaw, trackEndTick, visited );
				if ( nested != null )
					return nested;
			}

			return null;
		}

		return steps.ToArray();
	}

	private static float ReadSingleAt( BinaryReader reader, uint offset )
	{
		reader.BaseStream.Seek( offset, SeekOrigin.Begin );
		return reader.ReadSingle();
	}

	private static ushort ReadUInt16At( BinaryReader reader, uint offset )
	{
		reader.BaseStream.Seek( offset, SeekOrigin.Begin );
		return reader.ReadUInt16();
	}

	private static uint ReadUInt32At( BinaryReader reader, uint offset )
	{
		reader.BaseStream.Seek( offset, SeekOrigin.Begin );
		return reader.ReadUInt32();
	}

	private static bool IsValidRange( uint offset, long byteCount, long length )
		=> offset > 0 && byteCount >= 0 && (ulong)offset + (ulong)byteCount <= (ulong)length;

	private static bool IsValidOffset( uint offset, long length )
		=> offset > 0 && offset <= length - sizeof( uint );
}
