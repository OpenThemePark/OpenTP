using Godot;

/// <summary>
/// Large flat water plane rendered with water.gdshader.
/// Uses river2.fsh from the terrain WAD as the repeating water texture.
/// </summary>
public partial class WaterPlane : Node3D
{
	[Export] public string LevelName { get; set; } = "science";
	[Export] public float WaterY      { get; set; } = 0f;
	[Export] public float PlaneSize   { get; set; } = 4000f;

	private static readonly Shader WaterShader =
		GD.Load<Shader>( "res://shaders/water.gdshader" );

	// Called by Main._Ready() after TpiLoader.Init() — same pattern as LevelLoader.
	public override void _Ready() { }

	public void Spawn()
	{
		var fs = OpenTPW.Common.GlobalNamespace.FileSystem;

		// Try terrain WAD water texture; fall back to a solid blue colour swatch
		ImageTexture? tex = null;
		var texPath = $"levels/{LevelName}/terrain.wad/textures/river2.fsh";
		if ( fs.FileExists( texPath ) )
			tex = TpiLoader.LoadTexture( texPath );

		if ( tex == null )
		{
			GD.Print( "[WaterPlane] river2.fsh not found, using solid colour" );
			var img = Image.CreateFromData( 1, 1, false, Image.Format.Rgba8,
				new byte[] { 30, 100, 200, 200 } );
			tex = ImageTexture.CreateFromImage( img );
		}

		// Build a simple quad mesh
		var planeMesh = new PlaneMesh
		{
			Size        = new Vector2( PlaneSize, PlaneSize ),
			SubdivideDepth = 0,
			SubdivideWidth = 0,
		};

		var mat = new ShaderMaterial { Shader = WaterShader };
		mat.SetShaderParameter( "Color", tex );

		var instance = new MeshInstance3D
		{
			Mesh             = planeMesh,
			Name             = "WaterSurface",
			Position         = new Vector3( 0, WaterY, 0 ),
			RotationDegrees  = new Vector3( 90, 0, 90 ),
			MaterialOverride = mat,
		};

		AddChild( instance );
		GD.Print( $"[WaterPlane] Spawned ({PlaneSize}×{PlaneSize} at Y={WaterY})" );
	}
}
