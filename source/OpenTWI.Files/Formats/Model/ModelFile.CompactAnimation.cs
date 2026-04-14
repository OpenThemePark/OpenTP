using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace OpenTPW;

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
			// If neither morph nor transform decoded but we have valid frame timing,
			// treat as a texture-swap M-file — return true so ReadFromStream doesn't throw.
			return ok || TextureAnimationTiming != null;
		}
	}
	catch
	{
		CompactAnimation = null;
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

			// trackIndex (at +0x00) is the direct mesh index in the base model's mesh list.
			// The value at +0x14 is a Bullfrog internal handle, not a sequential mesh index —
			// for complex models (e.g. bridge.MD2 with 49 meshes) it contains packed flags/IDs
			// that are outside the valid mesh range.  Use trackIndex as the primary target and
			// keep the raw +0x14 value as the fallback for simpler models where it happens to
			// be a valid in-range mesh index.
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

	private static uint ReadUInt32At( BinaryReader reader, uint offset )
	{
		reader.BaseStream.Seek( offset, SeekOrigin.Begin );
		return reader.ReadUInt32();
	}

	private static bool IsValidOffset( uint offset, long length )
		=> offset > 0 && offset <= length - sizeof( uint );
}
