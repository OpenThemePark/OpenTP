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

	private ShaderMaterial? _skyMaterial;

	public override void _Process( double delta )
	{
		// Keep the sky box centred on the camera so it never moves relative to the viewer
		var cam = GetViewport().GetCamera3D();
		if ( cam != null )
			GlobalPosition = cam.GlobalPosition;
	}

	public void Spawn( string levelName )
	{
		LevelName = levelName;
		// The scene's sky already covers the background. A cube this large crosses the
		// camera's far plane and showed up as white slabs in front of that sky.
		var world = GetParent().GetNodeOrNull<WorldEnvironment>( "WorldEnvironment" );
		if ( world?.Environment is { BackgroundMode: Godot.Environment.BGMode.Sky, Sky: not null } )
			return;

		// Try to load sky.tga from the level folder (loose TGA, not inside a WAD)
		ImageTexture? tex = TryLoadSkyTexture();

		if ( tex == null )
		{
			GD.Print( "[SkyBox] No sky texture found, using solid colour" );
			// Sky blue: #4FD6FF  (matches original OpenTP Sky.cs hardcoded colour)
			var img = Image.CreateFromData( 1, 1, false, Image.Format.Rgba8,
				new byte[] { 79, 214, 255, 255 } );
			tex = ImageTexture.CreateFromImage( img );
		}

		if ( _skyMaterial != null )
		{
			_skyMaterial.SetShaderParameter( "Color", tex );
			return;
		}

		var boxMesh = new BoxMesh
		{
			Size = Vector3.One * BoxSize,
		};

		var mat = new ShaderMaterial { Shader = UnlitShader };
		mat.SetShaderParameter( "Color", tex );
		_skyMaterial = mat;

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
		// The VFS root is the game's Data folder, so try those virtual paths.
		string[] candidates = {
			$"levels/{LevelName}/sky/sky.tga",
			$"levels/{LevelName}/ssky/sky.tga",
		};

		foreach ( var path in candidates )
		{
			if ( !TpiLoader.TextureExists( path ) ) continue;
			try
			{
				var texture = TpiLoader.LoadTexture( path );
				if ( texture != null )
				{
					GD.Print( $"[SkyBox] Loaded {path}" );
					return texture;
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
