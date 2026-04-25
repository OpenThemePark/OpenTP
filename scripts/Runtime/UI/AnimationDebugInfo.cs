using Godot;
using System.Collections.Generic;
using System.Linq;

public static class AnimationDebugInfo
{
	public static List<Node> GetAnimationNodes( Node root )
	{
		var result = new HashSet<Node>();
		CollectAnimationNodes( root, result );
		CollectControllerAnimationNodes( root, result );
		return result
			.OrderBy( GetSortName, System.StringComparer.OrdinalIgnoreCase )
			.ThenBy( GetKind, System.StringComparer.OrdinalIgnoreCase )
			.ToList();
	}

	public static string GetSortName( Node node )
	{
		if ( !node.HasMeta( "dbg_anim_file" ) )
			return node.Name;
		return System.IO.Path.GetFileName( node.GetMeta( "dbg_anim_file" ).AsString() );
	}

	public static string GetDisplayName( Node node ) => GetSortName( node );

	public static string GetFamilyMarker( Node node )
	{
		if ( !TryGetAnimationFamilyMarker( node, out char marker ) )
			return "";

		return marker.ToString();
	}

	public static string GetFamilyDescription( Node node )
	{
		if ( !TryGetAnimationFamilyMarker( node, out char marker ) )
			return "";

		return TpiObjectInfo.DescribeAnimationFamilyMarker( marker.ToString() );
	}

	public static string GetFamilyDisplay( Node node )
	{
		string marker = GetFamilyMarker( node );
		if ( string.IsNullOrEmpty( marker ) )
			return "";

		string description = GetFamilyDescription( node );
		return string.IsNullOrWhiteSpace( description )
			? marker
			: $"{marker} ({description})";
	}

	public static string GetKind( Node node )
		=> node.HasMeta( "dbg_anim_kind" ) ? node.GetMeta( "dbg_anim_kind" ).AsString() : "?";

	public static string GetKindLabel( Node node )
	{
		string kind = GetKind( node );
		if ( string.Equals( kind, "construct-fallback", System.StringComparison.OrdinalIgnoreCase ) )
			return "Construct";
		if ( string.Equals( kind, "texture-swap", System.StringComparison.OrdinalIgnoreCase ) )
			return "Texture Swap";
		if ( string.Equals( kind, "compact", System.StringComparison.OrdinalIgnoreCase ) )
		{
			string stem = System.IO.Path.GetFileNameWithoutExtension( GetDisplayName( node ) ) ?? string.Empty;
			if ( stem.EndsWith( "c", System.StringComparison.OrdinalIgnoreCase ) )
				return "Construct";
			if ( stem.EndsWith( "m", System.StringComparison.OrdinalIgnoreCase ) )
				return "Idle";
			return "Compact";
		}

		return kind;
	}

	public static int GetFrames( Node node )
	{
		if ( node.HasMeta( "dbg_anim_display_frames" ) )
			return (int)node.GetMeta( "dbg_anim_display_frames" );
		return node.HasMeta( "dbg_anim_frames" ) ? (int)node.GetMeta( "dbg_anim_frames" ) : -1;
	}

	public static int GetFrameDurationMs( Node node )
		=> node.HasMeta( "dbg_anim_frame_ms" ) ? (int)node.GetMeta( "dbg_anim_frame_ms" ) : -1;

	public static int GetCurrentFrame( Node node )
	{
		if ( !node.HasMeta( "dbg_anim_current_frame" ) )
			return -1;

		int currentFrame = (int)node.GetMeta( "dbg_anim_current_frame" );
		int frames = GetFrames( node );
		if ( frames <= 0 )
			return currentFrame;

		return System.Math.Clamp( currentFrame, 0, frames - 1 );
	}

	public static string GetStatus( Node node )
		=> node.HasMeta( "dbg_anim_status" ) ? node.GetMeta( "dbg_anim_status" ).AsString() : "bound";

	public static string GetError( Node node )
		=> node.HasMeta( "dbg_anim_error" ) ? node.GetMeta( "dbg_anim_error" ).AsString() : "";

	public static string GetBaseReference( Node node )
	{
		if ( node.HasMeta( "dbg_anim_base_name" ) )
			return node.GetMeta( "dbg_anim_base_name" ).AsString();
		if ( node.HasMeta( "dbg_anim_base_stem" ) )
			return node.GetMeta( "dbg_anim_base_stem" ).AsString();
		return "";
	}

	public static string GetAffectedSurfaceSummary( Node node )
		=> node.HasMeta( "dbg_anim_surface_summary" ) ? node.GetMeta( "dbg_anim_surface_summary" ).AsString() : "";

	public static string GetAffectedMeshSummary( Node node )
		=> node.HasMeta( "dbg_anim_mesh_summary" ) ? node.GetMeta( "dbg_anim_mesh_summary" ).AsString() : "";

	public static int GetCycleDurationMs( Node node )
	{
		int frames = GetFrames( node );
		int frameMs = GetFrameDurationMs( node );
		return frames > 0 && frameMs > 0 ? frames * frameMs : -1;
	}

	public static bool IsSeekable( Node node )
		=> !string.Equals( GetKind( node ), "texture-swap", System.StringComparison.OrdinalIgnoreCase )
			&& string.Equals( GetStatus( node ), "bound", System.StringComparison.OrdinalIgnoreCase );

	public static string BuildListLabel( Node node, bool isPlaying )
	{
		string marker = isPlaying ? "> " : "  ";
		string name = GetDisplayName( node );
		string kind = GetKindLabel( node );
		string family = GetFamilyDisplay( node );
		string status = GetStatus( node );
		return string.IsNullOrWhiteSpace( family )
			? $"{marker}{name}  [{kind}]  [{status}]"
			: $"{marker}{name}  [{kind}]  [{family}]  [{status}]";
	}

	private static bool TryGetAnimationFamilyMarker( Node node, out char marker )
	{
		marker = '\0';
		if ( !node.HasMeta( "dbg_anim_file" ) )
			return false;

		string fileName = node.GetMeta( "dbg_anim_file" ).AsString();
		if ( string.IsNullOrWhiteSpace( fileName ) )
			return false;

		string stem = System.IO.Path.GetFileNameWithoutExtension( fileName );
		if ( string.IsNullOrWhiteSpace( stem ) )
			return false;

		int index = stem.Length - 1;
		while ( index >= 0 && char.IsDigit( stem[index] ) )
			index--;

		if ( index <= 0 )
			return false;

		char suffix = char.ToLowerInvariant( stem[index] );
		if ( suffix is not ( 'm' or 'c' or 'i' or 'x' ) )
			return false;

		marker = suffix;
		return true;
	}

	private static void CollectAnimationNodes( Node root, HashSet<Node> output )
	{
		if ( root.HasMeta( "dbg_anim_file" ) )
			output.Add( root );

		foreach ( var child in root.GetChildren() )
		{
			if ( child is Node childNode )
				CollectAnimationNodes( childNode, output );
		}
	}

	private static void CollectControllerAnimationNodes( Node root, HashSet<Node> output )
	{
		if ( root is HmpAnimator hmpAnimator )
		{
			foreach ( var (metadataNode, _) in hmpAnimator.PartBindings )
			{
				if ( GodotObject.IsInstanceValid( metadataNode ) && metadataNode.HasMeta( "dbg_anim_file" ) )
					output.Add( metadataNode );
			}
		}

		foreach ( var child in root.GetChildren() )
		{
			if ( child is Node childNode )
				CollectControllerAnimationNodes( childNode, output );
		}
	}
}
