using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace OpenTP;

public partial class ModelFile
{
	public sealed class CompactAnimationData
	{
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
	}

	public readonly record struct CompactRotationKeyframe( int TimeMs, Quaternion Rotation );
	public readonly record struct RangeData( ushort StartVertex, ushort VertexCount );

	private bool TryReadCompactAnimation( BinaryReader reader )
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
		if ( IsValidOffset( descriptorOffset, length ) )
		{
			bool ok = TryReadMorphCompactAnimation( reader, length, animationBlockOffset, secondaryBlockOffset, descriptorOffset, frameCount, frameDurationMs );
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
		for ( int i = 0; i < trackCount; i++ )
		{
			uint trackOffset = secondaryBlockOffset + (uint)(i * 0x40);
			int trackIndex = checked( (int)ReadUInt32At( reader, trackOffset ) );
			int startTimeMs = checked( (int)ReadUInt32At( reader, trackOffset + 0x08 ) );
			int endTimeMs = checked( (int)ReadUInt32At( reader, trackOffset + 0x0c ) );
			int keyframeCount = checked( (int)ReadUInt32At( reader, trackOffset + 0x10 ) );
			int targetMeshIndex = checked( (int)ReadUInt32At( reader, trackOffset + 0x14 ) );
			int rotationOffset = checked( (int)ReadUInt32At( reader, trackOffset + 0x1c ) );

			if ( keyframeCount <= 0 || !IsValidOffset( (uint)rotationOffset, length ) )
				continue;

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

			// Preserve both ids.  In some companions the +0x14 field is the real base-mesh index
			// (e.g. install1m.MD2 targets meshes 1..5), while in others it contains packed
			// internal handles that are out of range (e.g. bridge companions).  Runtime picks
			// the raw +0x14 target when it is valid, otherwise falls back to the sequential track id.
			tracks.Add( new CompactTransformTrack
			{
				TrackIndex = trackIndex,
				SourceTargetMeshIndex = targetMeshIndex,
				TargetMeshIndex = trackIndex,
				FallbackTargetMeshIndex = targetMeshIndex,
				StartTimeMs = startTimeMs,
				EndTimeMs = endTimeMs,
				RotationKeyframes = keyframes,
			} );
		}

		if ( tracks.Count == 0 )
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
			TransformPlayback = new CompactTransformPlaybackData
			{
				Tracks = tracks.ToArray(),
			},
		};

		return true;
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

	private static uint ReadUInt32At( BinaryReader reader, uint offset )
	{
		reader.BaseStream.Seek( offset, SeekOrigin.Begin );
		return reader.ReadUInt32();
	}

	private static bool IsValidOffset( uint offset, long length )
		=> offset > 0 && offset <= length - sizeof( uint );
}
