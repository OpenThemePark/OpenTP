using Godot;

public partial class ObjectInteractor
{
	// World 00527822. A type-1 attachment selects the ride. Append only
	// the new model to the parent's hit test, leaving the circuit untouched.
	internal void IncludeTrackAddon( Node3D model )
	{
		UpdateHoverState( false );
		CollectMeshInstances( model, _meshes );
		CacheOriginalMaterials();
		_hasLastHoverProbe = false;
	}
}
