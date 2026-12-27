using System.Numerics;

namespace OpenTP;

/// <summary>Track and stack attachment points in a native Inc pylon and its loft clip.</summary>
public sealed record CoasterPylonMotion( Vector3 Marker, float StackGap, ModelFile.CompactPositionTrack Lift )
{
	// 0046ec57..0046ed8c samples the animated track marker at the two
	// endpoints (+bc/+c0). +68/+6c are editor limits, not that interval.
	public float Height( float loft )
		=> Marker.Y + Lift.Sample( Math.Clamp( loft, 0, 1 ) * Lift.Times[^1] ).Y;

	// 0046ea6a..0046eb1a. The L animation moves both the rail marker
	// and a separate attachment for the next level. On Log Racer the
	// two translations differ, even at full extension.
	internal ModelFile.CompactPositionTrack? StackLift { get; init; }
	internal (int Mesh, int Number)[] LevelMeshes { get; init; } = [];
	public bool CanStack => StackLift != null && LevelMeshes.Length != 0;

	public float StackHeight( float loft )
		=> StackLift is { } lift
			? Marker.Y + StackGap + lift.Sample( Math.Clamp( loft, 0, 1 ) * lift.Times[^1] ).Y
			: Height( loft ) + StackGap;

	/// <summary>Local track contact for a regular Inc station. The caller adds
	/// the station datum to the middle marker and the individual terrain datum
	/// to each external support.</summary>
	public bool TryStationContact( ModelFile station, byte[] bytes, int number, out System.Numerics.Vector3 point )
	{
		point = default;
		if ( number is < 1 or > 3 || bytes.Length < 0x7c ) return false;
		int root = BitConverter.ToInt32( bytes, 0x78 );
		if ( root <= 0 || root > bytes.Length - 0x48 ||
			!station.TryGetMarker( bytes, 0x400000, number, out point ) ) return false;
		// 004ca073..85 replaces the root translation during placement. The
		// rest marker already includes the authored +44 (nonzero on Rocket).
		point.Y -= BitConverter.ToSingle( bytes, root + 0x44 );
		if ( !float.IsFinite( point.Y ) ) return false;
		// 00476ef3..f09 removes the station altitude on the outer pair.
		// 004728ed bypasses editor limits, 00472917..6a still clamps L.
		if ( number != 2 )
		{
			float low = Height( 0 ), high = Height( 1 );
			if ( !(high > low) ) return false;
			point.Y = Math.Clamp( point.Y, low, high );
		}
		return true;
	}

	public static CoasterPylonMotion? Read( ModelFile model, byte[] bytes, ModelFile animation )
	{
		if ( animation.CompactAnimation is not { } clip ) return null;
		// The standard three-point head has a central marker between In and
		// Out. A loop carries just one, displaced from the tower's centre.
		int key = model.TryGetMarker( bytes, 0x400000, 2, out var track ) ? 2 : 1;
		if ( key == 1 && !model.TryGetMarker( bytes, 0x400000, 1, out track ) ) return null;
		int table = BitConverter.ToInt32( bytes, 0x7c );
		int count = BitConverter.ToUInt16( bytes, 0x48 );
		int first = BitConverter.ToUInt16( bytes, 0x46 );
		ModelFile.CompactPositionTrack? LiftOf( int node )
		{
			// A marker can inherit its parent's animation, e.g. King Tut.
			for ( int depth = 0; depth < model.HierarchyNodes.Count && (uint)node < model.HierarchyNodes.Count; ++depth )
			{
				var lift = clip.PositionTracks.FirstOrDefault( t => t.NodeIndex == node );
				if ( lift is { Times.Length: >= 2 } ) return lift;
				node = model.HierarchyNodes[node].ParentIndex;
			}
			return null;
		}

		ModelFile.CompactPositionTrack? railLift = null, stackLift = null;
		var meshes = new List<(int, int)>();
		for ( int i = 0; i < count; ++i )
		{
			int record = table + 20 * i;
			uint flags = BitConverter.ToUInt32( bytes, record );
			int number = BitConverter.ToInt32( bytes, record + 4 );
			if ( (flags & 0x400000) != 0 && number == key ) railLift = LiftOf( first + i );
			if ( (flags & 0x100000) != 0 && number == 1 ) stackLift = LiftOf( first + i );
			if ( (flags & 0x80000) != 0 && number is >= 1 and <= 4 && first + i < model.HierarchyNodes.Count )
			{
				int index = model.HierarchyNodes[first + i].VisibleMeshIndex;
				if ( index >= 0 ) meshes.Add( (index, number) );
			}
		}
		if ( railLift == null ) return null;
		float gap = model.TryGetMarker( bytes, 0x100000, 1, out var stack ) ? stack.Y - track.Y : 0;
		return new( track, gap, railLift ) { StackLift = stackLift, LevelMeshes = meshes.ToArray() };
	}
}
