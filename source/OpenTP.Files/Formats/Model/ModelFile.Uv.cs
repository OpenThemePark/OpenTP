using System;
using System.Collections.Generic;
using System.IO;

namespace OpenTP;


public partial class ModelFile
{
	/// <summary>
	/// Texture coordinate keys of one node (track flag 0x10000, FUN_004e1fa0): one
	/// sequence per render vertex, in the order of the base mesh.
	/// </summary>
	public sealed record CompactUvTrack( int NodeIndex, ushort[][] Ticks, System.Numerics.Vector2[][] Values )
	{
		public System.Numerics.Vector2 Sample( int vertex, float tick )
		{
			var ticks = Ticks[vertex];
			var values = Values[vertex];
			int next = 0;
			while ( next < ticks.Length && ticks[next] <= tick ) next++;
			if ( next == 0 ) return values[0];
			if ( next == ticks.Length ) return values[^1];
			float t = (tick - ticks[next - 1]) / (ticks[next] - ticks[next - 1]);
			return System.Numerics.Vector2.Lerp( values[next - 1], values[next], t );
		}
	}

	// Descriptor: vertex count, (first key, key count) pairs, -, key ticks, key values.
	private static CompactUvTrack? ReadUvTrack( BinaryReader reader, long length, uint descriptor, int node )
	{
		if ( descriptor == 0 || !IsValidRange( descriptor, 20, length ) ) return null;
		uint count = ReadUInt32At( reader, descriptor );
		uint pairs = ReadUInt32At( reader, descriptor + 4 );
		uint times = ReadUInt32At( reader, descriptor + 12 );
		uint values = ReadUInt32At( reader, descriptor + 16 );
		if ( count == 0 || count > ushort.MaxValue || !IsValidRange( pairs, count * 4L, length ) ) return null;

		var ticks = new ushort[count][];
		var uvs = new System.Numerics.Vector2[count][];
		for ( uint i = 0; i < count; i++ )
		{
			int first = ReadUInt16At( reader, pairs + i * 4 );
			int keys = ReadUInt16At( reader, pairs + i * 4 + 2 );
			if ( keys == 0 || !IsValidRange( (uint)(times + first * 2L), keys * 2L, length )
				|| !IsValidRange( (uint)(values + first * 8L), keys * 8L, length ) )
				return null;
			ticks[i] = new ushort[keys];
			uvs[i] = new System.Numerics.Vector2[keys];
			reader.BaseStream.Position = times + first * 2L;
			for ( int k = 0; k < keys; k++ ) ticks[i][k] = reader.ReadUInt16();
			reader.BaseStream.Position = values + first * 8L;
			for ( int k = 0; k < keys; k++ ) uvs[i][k] = new System.Numerics.Vector2( reader.ReadSingle(), reader.ReadSingle() );
		}
		return new CompactUvTrack( node, ticks, uvs );
	}
}
