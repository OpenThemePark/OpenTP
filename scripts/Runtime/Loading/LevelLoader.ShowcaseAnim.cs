using Godot;
using System.Linq;

public partial class LevelLoader
{
	/// <summary>
	/// Flies the park's "Camera Path" object (Info.IsCameraPath). The native park
	/// opening plays it (005D0400, ids 1798, 2798, 3798, 4798).
	/// </summary>
	public bool PlayArrivalCamera()
	{
		var controller = GetNodeOrNull( "obstacles" )?.GetChildren()
			.Where( item => item.GetMeta( "dbg_is_camera_path", false ).AsBool() )
			.SelectMany( item => item.GetChildren().OfType<GodotRideVM>() )
			.FirstOrDefault();
		if ( controller == null )
		{
			GD.Print( $"[LevelLoader] {CurrentLevel}: no arrival camera path" );
			return false;
		}
		return controller.RequestOpen();
	}

	private static Node3D? FindNodeBySamId( Node root, int tileId )
	{
		foreach ( var child in root.GetChildren() )
		{
			if ( child is Node3D node3D &&
			     node3D.HasMeta( "dbg_sam_id" ) &&
			     TryGetMetadataInt( node3D, "dbg_sam_id", out int samId ) &&
			     samId == tileId )
				return node3D;

			var nested = FindNodeBySamId( child, tileId );
			if ( nested != null )
				return nested;
		}

		return null;
	}

	private static bool TryGetMetadataInt( GodotObject obj, string key, out int value )
	{
		value = 0;
		if ( !obj.HasMeta( key ) )
			return false;

		var meta = obj.GetMeta( key );
		switch ( meta.VariantType )
		{
			case Variant.Type.Int:
				value = (int)(long)meta;
				return true;
			case Variant.Type.Float:
				value = (int)(double)meta;
				return true;
			default:
				return false;
		}
	}
}
