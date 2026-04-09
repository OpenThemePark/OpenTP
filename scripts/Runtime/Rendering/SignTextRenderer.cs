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

	/// <summary>Split the rendered texture evenly across all targets from left to right.</summary>
	public bool SplitAcrossTargets { get; set; } = false;

	/// <summary>Text color (RGBA). Default is white.</summary>
	public Color TextColor { get; set; } = Colors.White;

	/// <summary>Outline color used to improve readability against busy sign art.</summary>
	public Color OutlineColor { get; set; } = Colors.Transparent;

	/// <summary>Outline thickness in pixels.</summary>
	public int OutlineSize { get; set; } = 0;

	/// <summary>Font size. If 0, will be calculated as Height/6 (minimum 18).</summary>
	public int FontSize { get; set; } = 0;

	/// <summary>Placement rectangle for the text inside the sign texture.</summary>
	public Rect2I TextRect { get; set; } = new Rect2I( 0, 0, 0, 0 );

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

		var canvas = new Control
		{
			Size = new Vector2( Width, Height ),
		};
		canvas.SetAnchorsPreset( Control.LayoutPreset.FullRect );

		var label = BuildLabel();
		canvas.AddChild( label );
		_viewport.AddChild( canvas );
		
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
		var textRect = ResolveTextRect();
		GD.Print( $"[SignTextRenderer] Building label for '{this.Text}' : font={FontPath} size={textRect.Size} pos={textRect.Position} color={TextColor}" );
		var label = new Label
		{
			Text                 = this.Text,
			Position             = textRect.Position,
			Size                 = textRect.Size,
			AutowrapMode         = TextServer.AutowrapMode.Word,
			HorizontalAlignment  = this.HorizontalAlignment,
			VerticalAlignment    = this.VerticalAlignment,
		};

		// Apply text color from configuration
		label.AddThemeColorOverride( "font_color", TextColor );
		label.AddThemeColorOverride( "font_outline_color", OutlineColor );
		label.AddThemeConstantOverride( "outline_size", OutlineSize );

		if ( !string.IsNullOrEmpty( FontPath ) )
		{
			var fontFile = ResourceLoader.Load<FontFile>( FontPath );
			if ( fontFile != null )
			{
				int fontSize = ComputeFontSize( textRect );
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

	private Rect2 ResolveTextRect()
	{
		if ( TextRect.Size.X > 0 && TextRect.Size.Y > 0 )
			return new Rect2( TextRect.Position, TextRect.Size );

		return new Rect2( Vector2.Zero, new Vector2( Width, Height ) );
	}

	private int ComputeFontSize( Rect2 textRect )
	{
		int baseSize = FontSize > 0 ? FontSize : System.Math.Max( Height / 6, 18 );
		int longestWord = GetLongestWordLength();
		int widthLimited = longestWord > 0
			? (int)System.MathF.Floor( textRect.Size.X / (longestWord * 0.6f) )
			: baseSize;
		int lineCount = System.Math.Max( 1, CountWords() );
		int heightLimited = (int)System.MathF.Floor( textRect.Size.Y / (lineCount + 2.5f) );

		int resolved = System.Math.Min( baseSize, System.Math.Max( 12, widthLimited ) );
		resolved = System.Math.Min( resolved, System.Math.Max( 12, heightLimited ) );
		return System.Math.Clamp( resolved, 12, 96 );
	}

	private int GetLongestWordLength()
	{
		int best = 0;
		foreach ( var part in Text.Split( new[] { ' ', '-', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries ) )
			best = System.Math.Max( best, part.Length );
		return best;
	}

	private int CountWords()
	{
		int count = Text.Split( new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries ).Length;
		return count > 0 ? count : 1;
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

		for ( int targetIndex = 0; targetIndex < Targets.Count; targetIndex++ )
		{
			var (mesh, surfaceIndex) = Targets[targetIndex];
			if ( !IsInstanceValid( mesh ) )
				continue;

			var mat = mesh.GetActiveMaterial( surfaceIndex ) as ShaderMaterial;
			var targetImage = SliceImageForTarget( image, targetIndex, Targets.Count );
			var texture = ImageTexture.CreateFromImage( targetImage );
			mat?.SetShaderParameter( "Color", texture );
		}

		QueueFree();
	}

	private Image SliceImageForTarget( Image image, int targetIndex, int targetCount )
	{
		if ( !SplitAcrossTargets || targetCount <= 1 )
			return image;

		int startX = image.GetWidth() * targetIndex / targetCount;
		int endX = image.GetWidth() * (targetIndex + 1) / targetCount;
		int sliceWidth = System.Math.Max( 1, endX - startX );
		return image.GetRegion( new Rect2I( startX, 0, sliceWidth, image.GetHeight() ) );
	}

	public override void _ExitTree()
	{
		_viewport?.QueueFree();
		_viewport = null;
	}
}
