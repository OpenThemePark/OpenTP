using Godot;

public partial class LevelLoader
{
	// The Water tunnel's inside (mesh Box05) is the only user of these textures. The data
	// carries no shadow for it; the factor is OpenTPI's own.
	private static readonly string[] TunnelInside = { "buflow", "fot5", "iceroofy", "polbear", "walrus" };
	private const float TunnelInsideLight = 0.65f;

	private void ShadeTunnelInside()
	{
		if ( !CurrentLevel.Equals( "water", System.StringComparison.OrdinalIgnoreCase ) ||
			 GetNodeOrNull( "obstacles/tunnel" ) is not { } tunnel )
			return;
		foreach ( var node in tunnel.FindChildren( "*", "MeshInstance3D", true, false ) )
		{
			if ( node is not MeshInstance3D mesh || !mesh.HasMeta( "SurfaceNames" ) ) continue;
			var names = mesh.GetMeta( "SurfaceNames" ).AsString().Split( '|' );
			for ( int i = 0; i < names.Length; i++ )
				if ( System.Array.Exists( TunnelInside, name => name.Equals( names[i], System.StringComparison.OrdinalIgnoreCase ) ) &&
					 mesh.GetSurfaceOverrideMaterial( i ) is ShaderMaterial material )
					// TileBrightness scales linear light; the factor is of what is seen.
					material.SetShaderParameter( "TileBrightness", Mathf.Pow( TunnelInsideLight, 2.2f ) );
		}
	}
}
