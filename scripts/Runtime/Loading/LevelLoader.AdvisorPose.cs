using System.Collections.Generic;
using System.Linq;
using N = System.Numerics;
using Model = OpenTP.ModelFile;

public partial class LevelLoader
{
	private static readonly System.Lazy<Godot.Shader> AdvisorGloveShader = new( () => new Godot.Shader
	{
		Code = """
			shader_type spatial;
			render_mode cull_disabled, diffuse_lambert, specular_disabled;
			uniform sampler2D Color : source_color, filter_linear, repeat_disable;
			void fragment() {
				ALBEDO = texture(Color, UV).rgb;
				if (NORMAL.z < 0.0) NORMAL = -NORMAL;
			}
			"""
	} );

	// A manual replay can interrupt a blink. M14 hides the lids at tick
	// zero but has no corresponding open-eye key, so restore initial visibility.
	internal void ResetAdvisorPose( Godot.MeshInstance3D mesh, int[] hiddenAtRest )
	{
		_hiddenMeshes[mesh] = hiddenAtRest.ToDictionary( part => part, _ => new HashSet<int> { -1 } );
		foreach ( var clip in _compactTerrainAnimations )
			if ( clip.Instance == mesh ) clip.LastSeekFraction = -1f;
	}

	// The global advisor has three animated helpers between renderable nodes.
	// Keep their original node indices (+0x14 in each MD2 track). The generic
	// mesh-only rotation map drops them when the static hierarchy is collapsed.
	private sealed class AdvisorPose
	{
		private readonly record struct Joint( int Mesh, N.Matrix4x4 Local, int[] Parents );
		private readonly List<Joint> _joints = new();
		private readonly Dictionary<int, Model.CompactTransformTrack> _rotations;
		private readonly Dictionary<int, Model.CompactPositionTrack> _positions;

		public AdvisorPose( SpawnedModelInfo model, Model.CompactAnimationData clip )
		{
			_rotations = clip.TransformPlayback!.Tracks.ToDictionary( t => t.SourceTargetMeshIndex & 0xffff );
			_positions = clip.PositionTracks.ToDictionary( t => t.NodeIndex );
			foreach ( var node in model.Hierarchy )
			{
				if ( !node.IsRenderable ) continue;
				var chain = new List<int>();
				int parent = node.ParentIndex;
				while ( parent >= 0 && !model.Hierarchy[parent].IsRenderable && _rotations.ContainsKey( parent ) )
				{
					chain.Add( parent );
					parent = model.Hierarchy[parent].ParentIndex;
				}
				if ( chain.Count == 0 || !N.Matrix4x4.Invert( node.HelperFrame, out var inverse ) ) continue;
				int mesh = node.VisibleMeshIndex;
				_joints.Add( new Joint( mesh, model.SourceMeshes[mesh].TransformMatrix * inverse, chain.ToArray() ) );
			}
		}

		public void Apply( N.Matrix4x4[] local, N.Quaternion?[] rotations, float tick )
		{
			foreach ( var joint in _joints )
			{
				var pose = joint.Local;
				if ( rotations[joint.Mesh] is {} rotation )
				{
					pose = N.Matrix4x4.CreateFromQuaternion( rotation ) * N.Matrix4x4.CreateTranslation( pose.Translation );
					rotations[joint.Mesh] = null;
				}
				foreach ( int parent in joint.Parents )
				{
					var frame = N.Matrix4x4.CreateFromQuaternion( SampleRotationTrack( _rotations[parent], tick )!.Value );
					if ( _positions.TryGetValue( parent, out var position ) ) frame.Translation = position.Sample( tick );
					pose *= frame;
				}
				local[joint.Mesh] = pose;
			}
		}
	}
}
