using System;
using System.IO;

namespace OpenTP;

public partial class ModelFile
{
	/// <summary>Node visibility keys (track flag 0x20000, Game.exe 004DDAE0).</summary>
	public sealed record CompactVisibilityTrack( int NodeIndex, short[] Keys )
	{
		/// <summary>
		/// Each key is a tick; a positive key shows the node, zero or negative hides it.
		/// Returns null before the first key, which leaves the node unchanged.
		/// </summary>
		public bool? Sample( double tick )
		{
			for ( int i = Keys.Length - 1; i >= 0; i-- )
				if ( Math.Abs( (int)Keys[i] ) <= (int)tick ) return Keys[i] > 0;
			return null;
		}
	}

	private static CompactVisibilityTrack? ReadVisibilityTrack( BinaryReader reader, long length, uint offset, int count, int node )
	{
		if ( count == 0 || offset == 0 || !IsValidRange( offset, count * 2, length ) ) return null;
		var keys = new short[count];
		for ( int i = 0; i < count; i++ )
			keys[i] = unchecked( (short)ReadUInt16At( reader, offset + (uint)(i * 2) ) );
		return new CompactVisibilityTrack( node, keys );
	}
}
