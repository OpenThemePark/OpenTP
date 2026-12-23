using Godot;
using System.Collections.Generic;
using N = System.Numerics;

public partial class LevelLoader
{
	// The native node state keeps its route pose after the moving clip ends, so an
	// idle clip (helicopter rotors) must not send the body back to its bind pose.
	private readonly Dictionary<MeshInstance3D, Dictionary<int, (N.Matrix4x4 Local, N.Quaternion? Rotation, bool Oriented)>> _routePoses = new();

	private void ApplyRoutePoses( CompactTerrainAnimationState anim, float tick, N.Matrix4x4[] local, N.Quaternion?[] rotations )
	{
		_routePoses.TryGetValue( anim.Instance, out var held );
		foreach ( var (mesh, track) in anim.RouteTracks )
		{
			if ( track.Sample( tick ) is not {} percent ) continue;
			var source = anim.SourceMeshes[mesh];
			var point = source.Route!.Sample( percent );
			local[mesh].Translation = N.Vector3.Transform( new N.Vector3( point.X, point.Y, point.Z ), source.RouteFrame );
			if ( track.Orient )
			{
				var tangent = source.Route.Tangent( percent );
				var up = track.KeepUp ? new N.Vector3( local[mesh].M21, local[mesh].M22, local[mesh].M23 )
					: N.Vector3.TransformNormal( N.Vector3.UnitY, source.RouteFrame );
				OrientAlongRoute( ref local[mesh],
					N.Vector3.TransformNormal( new N.Vector3( tangent.X, tangent.Y, tangent.Z ), source.RouteFrame ), up );
				rotations[mesh] = null;
			}
			if ( held == null ) _routePoses[anim.Instance] = held = new();
			held[mesh] = (local[mesh], rotations[mesh], track.Orient);

			// With a single vehicle, the script's sounds travel with it.
			if ( anim.RouteTracks.Length == 1 &&
				anim.Instance.GetParent()?.GetNodeOrNull<Node3D>( "ParkSounds" ) is {} sounds )
				sounds.Position = anim.Instance.Transform * GameToGodot( local[mesh].Translation );
		}
		if ( held == null ) return;

		foreach ( var (mesh, pose) in held )
		{
			if ( rotations[mesh] != null && !pose.Oriented )
				local[mesh].Translation = pose.Local.Translation;
			else
				(local[mesh], rotations[mesh]) = (pose.Local, pose.Rotation);
		}
	}

	// Game.exe 004DC720: rows are right = up x tangent, tangent x right, then the tangent.
	private static void OrientAlongRoute( ref N.Matrix4x4 local, N.Vector3 tangent, N.Vector3 up )
	{
		var right = N.Vector3.Cross( up, tangent );
		if ( tangent.LengthSquared() < 1e-6f || right.LengthSquared() < 1e-6f ) return;
		var forward = N.Vector3.Normalize( tangent );
		right = N.Vector3.Normalize( right );
		up = N.Vector3.Cross( forward, right );
		(local.M11, local.M12, local.M13) = (right.X, right.Y, right.Z);
		(local.M21, local.M22, local.M23) = (up.X, up.Y, up.Z);
		(local.M31, local.M32, local.M33) = (forward.X, forward.Y, forward.Z);
	}

	private static (int Mesh, OpenTP.ModelFile.CompactPathTrack Track)[] BindRouteTracks(
		SpawnedModelInfo spawned, OpenTP.ModelFile.CompactAnimationData anim )
	{
		var bound = new List<(int, OpenTP.ModelFile.CompactPathTrack)>();
		foreach ( var track in anim.PathTracks )
		{
			if ( track.NodeIndex >= spawned.Hierarchy.Count || !spawned.Hierarchy[track.NodeIndex].IsRenderable ) continue;
			int mesh = spawned.Hierarchy[track.NodeIndex].VisibleMeshIndex;
			if ( mesh < spawned.SourceMeshes.Length && spawned.SourceMeshes[mesh].Route != null )
				bound.Add( (mesh, track) );
		}
		return bound.ToArray();
	}
}
