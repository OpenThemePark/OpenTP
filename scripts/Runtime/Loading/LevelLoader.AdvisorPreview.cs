using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	public Node3D BuildAdvisorPreviewNode()
	{
		var root = new Node3D { Name = "advisor_preview" };
		if ( _fs == null )
			return root;

		var advisorBase = ResolveVfsPath( "global/Advisor" );
		if ( !VfsDirExists( advisorBase ) )
		{
			GD.PrintErr( $"[LevelLoader] Advisor preview source not found: {advisorBase}" );
			return root;
		}

		var localTex = new Dictionary<string, ImageTexture>( System.StringComparer.OrdinalIgnoreCase );
		MergeInto( localTex, LoadTextureDir( advisorBase ), overwrite: true );
		MergeInto( localTex, LoadTextureDir( $"{advisorBase}/textures" ), overwrite: true );
		MergeInto( localTex, LoadTextureDir( $"{advisorBase}/stexture" ), overwrite: true );

		LoadWadMeshes(
			advisorBase,
			localTex,
			root,
			"advisor-preview",
			texAnimEnabled: true );

		root.SetMeta( "dbg_preview_source", advisorBase );
		root.SetMeta( "dbg_preview_kind", "advisor" );
		return root;
	}
}
