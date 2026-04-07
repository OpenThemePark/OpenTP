using Godot;
using System.Collections.Generic;

/// <summary>
/// Deferred sign text renderer.  Created during level load by <c>LevelLoader.ApplySignsToChildren</c>.
/// On the first process frame after entering the tree it renders <see cref="Text"/> into a
/// SubViewport with a transparent background using the font specified by <see cref="FontPath"/>,
/// then applies the resulting texture to every target mesh surface via the terrain shader's
/// <c>Color</c> parameter.  The node removes itself after applying.
/// </summary>
public partial class SignTextRenderer : Node
{
	/// <summary>Text to display (typically the ride/shop/feature name).</summary>
	public string Text { get; set; } = "";

	/// <summary>
	/// Godot resource path to the font file (e.g. <c>res://extracted/fonts/arial.ttf</c>).
	/// Leave empty to fall back to the engine default font.
	/// </summary>
	public string FontPath { get; set; } = "";

	/// <summary>Texture width in pixels (from SGN header).</summary>
	public int Width { get; set; } = 256;

	/// <summary>Texture height in pixels (from SGN header).</summary>
	public int Height { get; set; } = 256;

	/// <summary>Mesh surfaces that will receive the rendered texture.</summary>
	public List<(MeshInstance3D Mesh, int SurfaceIndex)> Targets { get; set; } = new();

	/// <summary>Text color (RGBA). Default is white.</summary>
	public Color TextColor { get; set; } = Colors.White;

	/// <summary>Font size. If 0, will be calculated as Height/6 (minimum 18).</summary>
	public int FontSize { get; set; } = 0;

	/// <summary>Horizontal text alignment.</summary>
	public HorizontalAlignment HorizontalAlignment { get; set; } = HorizontalAlignment.Center;

	/// <summary>Vertical text alignment.</summary>
	public VerticalAlignment VerticalAlignment { get; set; } = VerticalAlignment.Center;

	private SubViewport? _viewport;

	private bool _initialized = false;

	public override void _Ready()
	{
		_viewport = new SubViewport
		{
			Size                    = new Vector2I( Width, Height ),
			TransparentBg           = true,
			RenderTargetUpdateMode  = SubViewport.UpdateMode.Once,
			RenderTargetClearMode   = SubViewport.ClearMode.Always,
		};

		var label = BuildLabel();
		_viewport.AddChild( label );
		
		// Flag to defer setup until next frame to avoid "parent is busy" error during level load
		_initialized = false;
	}

	public override void _Process(double delta)
	{
		if (_initialized) return;
		_initialized = true;

		// Add viewport to root after frame processing
		GetTree().Root.AddChild(_viewport);

		// Capture after the next rendered frame so the SubViewport has had time to draw.
		GetTree().ProcessFrame += CaptureAndApply;
		
		SetProcess(false);
	}

	private Label BuildLabel()
	{
		GD.Print( $"[SignTextRenderer] Building label for '{this.Text}' : font: {FontPath} | color: {TextColor} | align: ({HorizontalAlignment}, {VerticalAlignment})" );
		var label = new Label
		{
			Text                 = this.Text,
			Position             = Vector2.Zero,
			Size                 = new Vector2( Width, Height ),
			AutowrapMode         = TextServer.AutowrapMode.Word,
			HorizontalAlignment  = this.HorizontalAlignment,
			VerticalAlignment    = this.VerticalAlignment,
		};

		// Apply text color from configuration
		label.AddThemeColorOverride( "font_color", TextColor );

		if ( !string.IsNullOrEmpty( FontPath ) )
		{
			var fontFile = ResourceLoader.Load<FontFile>( FontPath );
			if ( fontFile != null )
			{
				int fontSize = FontSize > 0 ? FontSize : System.Math.Max( Height / 6, 18 );
				label.AddThemeFontOverride( "font", fontFile );
				label.AddThemeFontSizeOverride( "font_size", fontSize );
				GD.Print( $"[SignTextRenderer] Font size: {fontSize}" );
			}
			else
			{
				GD.PrintErr( $"[SignTextRenderer] Could not load font: {FontPath}" );
			}
		}

		return label;
	}

	private void CaptureAndApply()
	{
		if ( _viewport == null )
		{
			QueueFree();
			return;
		}

		var vpTexture = _viewport.GetTexture();
		var image     = vpTexture?.GetImage();

		_viewport.QueueFree();
		_viewport = null;

		if ( image == null || image.IsEmpty() )
		{
			GD.PrintErr( $"[SignTextRenderer] Empty viewport image for '{Text}'" );
			QueueFree();
			return;
		}

		var texture = ImageTexture.CreateFromImage( image );

		foreach ( var (mesh, surfaceIndex) in Targets )
		{
			if ( !IsInstanceValid( mesh ) )
				continue;

			var mat = mesh.GetActiveMaterial( surfaceIndex ) as ShaderMaterial;
			mat?.SetShaderParameter( "Color", texture );
		}

		GD.Print( $"[SignTextRenderer] '{Text}' applied to {Targets.Count} surface(s)" );
		QueueFree();
	}

	public override void _ExitTree()
	{
		_viewport?.QueueFree();
		_viewport = null;
	}
}
