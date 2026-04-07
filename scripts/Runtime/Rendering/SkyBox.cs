using Godot;

/// <summary>
/// Inverted cube sky box rendered with unlit.gdshader.
/// Uses sky.tga from the level sky/ folder if present,
/// otherwise falls back to a solid sky-blue colour.
/// </summary>
public partial class SkyBox : Node3D
{
	[Export] public string LevelName { get; set; } = "science";
	[Export] public float  BoxSize   { get; set; } = 10000f;

	private static readonly Shader UnlitShader =
		GD.Load<Shader>( "res://shaders/unlit.gdshader" );

	// Called by Main._Ready() after TpiLoader.Init() — same pattern as LevelLoader.
	public override void _Ready() { }

	public override void _Process( double delta )
	{
		// Keep the sky box centred on the camera so it never moves relative to the viewer
		var cam = GetViewport().GetCamera3D();
		if ( cam != null )
			GlobalPosition = cam.GlobalPosition;
	}

	public void Spawn()
	{
		// Try to load sky.tga from the level folder (loose TGA, not inside a WAD)
		ImageTexture? tex = TryLoadSkyTexture();

		if ( tex == null )
		{
			GD.Print( "[SkyBox] No sky texture found, using solid colour" );
			// Sky blue: #4FD6FF  (matches original OpenTPW Sky.cs hardcoded colour)
			var img = Image.CreateFromData( 1, 1, false, Image.Format.Rgba8,
				new byte[] { 79, 214, 255, 255 } );
			tex = ImageTexture.CreateFromImage( img );
		}

		var boxMesh = new BoxMesh
		{
			Size = Vector3.One * BoxSize,
		};

		var mat = new ShaderMaterial { Shader = UnlitShader };
		mat.SetShaderParameter( "Color", tex );

		// Negative scale inverts the normals so we see the inside of the cube
		var instance = new MeshInstance3D
		{
			Mesh  = boxMesh,
			Name  = "SkyMesh",
			Scale = new Vector3( -1, -1, -1 ),
			MaterialOverride = mat,
		};

		AddChild( instance );
		GD.Print( "[SkyBox] Spawned" );
	}

	private ImageTexture? TryLoadSkyTexture()
	{
		// sky/ and ssky/ folders hold loose TGA files, not inside a WAD —
		// resolve them via the OS path alongside the level folder.
		var fs = OpenTPW.Common.GlobalNamespace.FileSystem;

		// The VFS root maps to OGData/Data/, so try those virtual paths.
		string[] candidates = {
			$"levels/{LevelName}/sky/sky.tga",
			$"levels/{LevelName}/ssky/sky.tga",
		};

		foreach ( var path in candidates )
		{
			if ( !fs.FileExists( path ) ) continue;
			try
			{
				var bytes = fs.ReadAllBytes( path );
				var img   = new Image();
				var err   = img.LoadTgaFromBuffer( bytes );
				if ( err == Error.Ok )
				{
					GD.Print( $"[SkyBox] Loaded {path}" );
					return ImageTexture.CreateFromImage( img );
				}
			}
			catch ( System.Exception ex )
			{
				GD.PrintErr( $"[SkyBox] Failed to load {path}: {ex.Message}" );
			}
		}
		return null;
	}
}
