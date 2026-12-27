using System;
using System.Linq;
using System.Numerics;

namespace OpenTP;

public partial class ModelFile
{
	/// <summary>
	/// The rest position of a numbered model node, as scripts name them: table at +0x7c of
	/// 20 byte entries (type bits, number), looked up as Game.exe:0049a3d0 does.
	/// </summary>
	/// <param name="bytes">The file this model was read from.</param>
	public bool TryGetMarker( byte[] bytes, uint kind, int number, out System.Numerics.Vector3 position )
	{
		bool found = TryGetMarkerTransform( bytes, kind, number, out var matrix, out _ );
		position = matrix.Translation;
		return found;
	}

	/// <summary>Rest frame of the marker, including its parents, in game coordinates.</summary>
	public bool TryGetMarkerTransform( byte[] bytes, uint kind, int number, out Matrix4x4 transform, out uint nodeFlags )
	{
		transform = Matrix4x4.Identity;
		nodeFlags = 0;
		int table = BitConverter.ToInt32( bytes, 0x7c );
		int count = BitConverter.ToUInt16( bytes, 0x48 );
		int first = BitConverter.ToUInt16( bytes, 0x46 );
		int meshes = BitConverter.ToUInt16( bytes, 0x44 );
		for ( int i = 0; i < count; i++ )
		{
			int record = checked(table + 20 * i);
			if ( (BitConverter.ToUInt32( bytes, record ) & kind) == 0 || BitConverter.ToInt32( bytes, record + 4 ) != number )
				continue;

			int ordinal = first + i;
			int offset = ordinal < meshes ? BitConverter.ToInt32( bytes, 0x70 ) + ordinal * 0xa0
				: BitConverter.ToInt32( bytes, 0x74 ) + (ordinal - meshes) * 0x58;
			var node = HierarchyNodes.FirstOrDefault( part => part.Offset == (uint)offset );
			if ( node == null ) return false;
			nodeFlags = BitConverter.ToUInt32( bytes, offset );
			for ( int depth = 0; node != null && depth < HierarchyNodes.Count; depth++ )
			{
				int at = checked((int)node.Offset + 16);
				float F( int n ) => BitConverter.ToSingle( bytes, at + 4 * n );
				transform *= new System.Numerics.Matrix4x4( F( 0 ), F( 1 ), F( 2 ), F( 3 ), F( 4 ), F( 5 ), F( 6 ), F( 7 ),
					F( 8 ), F( 9 ), F( 10 ), F( 11 ), F( 12 ), F( 13 ), F( 14 ), F( 15 ) );
				node = node.ParentIndex >= 0 ? HierarchyNodes[node.ParentIndex] : null;
			}

			return float.IsFinite( transform.M41 + transform.M42 + transform.M43 );
		}

		return false;
	}
}
