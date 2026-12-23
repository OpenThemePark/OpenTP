using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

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
	public FontFile? SecondFont { get; set; }
	public FontFile? SignFont { get; set; }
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

	private static readonly Shader LetterShader = GD.Load<Shader>("res://shaders/sign_lettering.gdshader");
	private static readonly Shader SurfaceShader = GD.Load<Shader>("res://shaders/sign_surface.gdshader");
	private bool _styled;
	private SubViewport? _viewport;

	private bool _initialized = false;

	// A sign looks the same on every instance: clones reuse the first rendering.
	private static readonly Dictionary<(string, int, int, int, Color, bool, string, string), ImageTexture[]> Rendered = new();
	private Task<Image[]>? _finishing;

	// Content, not instances: every clone reloads its SGN bytes and fonts.
	private (string, int, int, int, Color, bool, string, string) _cacheKey;

	private (string, int, int, int, Color, bool, string, string) BuildCacheKey()
		=> (Text, Width, Height, Targets.Count, TextColor, SplitAcrossTargets,
			StyleData == null ? "" : System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(StyleData)),
			$"{FontPath}|{SignFont?.GetFontName()}|{SignFont?.GetFontStyleName()}|{SecondFont?.GetFontName()}");

	public override void _Ready()
	{
		// Cap the longest side for oversized custom panels: reading back and
		// finishing a 4096 pixel panel stalled the menu for over 200 ms.
		int factor = Mathf.Clamp(2048 / Mathf.Max(Width, Height), 1, 4);
		Width *= factor;
		Height *= factor;
		FontSize *= factor;
		OutlineSize *= factor;
		TextRect = new Rect2I(TextRect.Position * factor, TextRect.Size * factor);
		_cacheKey = BuildCacheKey();
		if (Rendered.ContainsKey(_cacheKey)) return;
		_viewport = new SubViewport
		{
			Size                    = new Vector2I( Width, Height ),
			Disable3D = true,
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
		_twoLines = label.Text.Contains('\n');
		if (_twoLines)
		{
			string[] parts = label.Text.Split('\n', 2);
			for (int i=0; i<2; i++)
			{
				var row = i == 0 ? label : BuildLabel();
				row.Text = parts[i];
				row.Size = new Vector2(Width, Height/2);
				row.Position = new Vector2(0, i*Height/2);
				if (i == 1 && SecondFont != null) row.AddThemeFontOverride("font", SecondFont);
				var font = row.GetThemeFont("font");
				int size = row.GetThemeFontSize("font_size");
				while (size > 1 && (font.GetHeight(size) > Height/2-4 ||
					font.GetStringSize(parts[i], HorizontalAlignment.Left, -1, size).X > Width-6)) size--;
				row.AddThemeFontSizeOverride("font_size",size);
				canvas.AddChild(row);
			}
		}
		else canvas.AddChild(label);
		_viewport.AddChild( canvas );
		
		// Flag to defer setup until next frame to avoid "parent is busy" error during level load
		_initialized = false;
	}

	public override void _Process(double delta)
	{
		// Each pass needs one completed frame. Keep the callback local to this
		// node so removing a preview mid-render also cancels its pending work.
		if (_finishing != null)
		{
			if (_finishing.IsCompleted) Publish();
			return;
		}
		if (Rendered.TryGetValue(_cacheKey, out var cached))
		{
			Apply(cached);
			return;
		}
		if (!_initialized)
		{
			_initialized = true;
			GetTree().Root.AddChild(_viewport);
			return;
		}
		CaptureAndApply();
	}

	private Label BuildLabel()
	{
		var textRect = ResolveTextRect();
		var label = new Label
		{
			Text                 = this.Text,
			Position             = textRect.Position,
			Size                 = textRect.Size,
			AutowrapMode         = TextServer.AutowrapMode.Off,
			HorizontalAlignment  = this.HorizontalAlignment,
			VerticalAlignment    = this.VerticalAlignment,
		};

		// Apply text color from configuration
		label.AddThemeColorOverride( "font_color", TextColor );
		label.AddThemeColorOverride( "font_outline_color", OutlineColor );
		label.AddThemeConstantOverride( "outline_size", StyleData == null ? OutlineSize : 0 );

		if ( SignFont != null || !string.IsNullOrEmpty( FontPath ) )
		{
			var fontFile = SignFont ?? ResourceLoader.Load<FontFile>( FontPath );
			if ( fontFile != null )
			{
				int fontSize = ComputeFontSize( textRect, fontFile );
				// Prefer two balanced lines only when fitting a single line shrinks the lettering.
				if (fontSize < FontSize && !Text.Contains('\n'))
				{
					string original = Text;
					for (int k = 1; k < original.Length - 1; k++)
					{
						if (original[k] != ' ') continue;
						Text = original[..k] + "\n" + original[(k+1)..];
						int candidate = ComputeFontSize(textRect, fontFile);
						if (candidate <= fontSize) continue;
						fontSize = candidate;
						label.Text = Text;
					}
					Text = original;
				}
				label.AddThemeFontOverride( "font", fontFile );
				label.AddThemeFontSizeOverride( "font_size", fontSize );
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

	private int ComputeFontSize( Rect2 rect, Font font )
	{
		int lo = 1, hi = System.Math.Max(1, FontSize);
		while (lo < hi)
		{
			int mid = (lo + hi + 1) / 2;
			var size = font.GetMultilineStringSize(Text, HorizontalAlignment.Left, -1, mid);
			if (size.X + 2 * OutlineSize <= rect.Size.X && size.Y + 2 * OutlineSize <= rect.Size.Y)
				lo = mid;
			else hi = mid - 1;
		}
		return lo;
	}

	public byte[]? StyleData { get; set; }
	private bool _twoLines;

	// Each SGN strip has a 12-byte width/height/stride header and ARGB pixels.
	// Use row averages to avoid aliasing the small dither pattern on large signs.
	private bool ShadeSign(Image image, float aspect)
	{
		var data = StyleData;
		if (data == null || data.Length < 0x3ad) return false;
		var ramps = new List<Color[]>();
		int pos = 0x3a1;
		while (ramps.Count < 2 && pos + 12 <= data.Length)
		{
			int w = System.BitConverter.ToInt32(data,pos), h = System.BitConverter.ToInt32(data,pos+4);
			if (w is < 1 or > 512 || h is < 2 or > 512 || System.BitConverter.ToInt32(data,pos+8) != 4 ||
				pos + 12 + w*h*4 > data.Length) break;
			pos += 12;
			var rows = new Color[h];
			for (int y=0; y<h; y++)
			{
				int r=0, g=0, b=0;
				for (int x=0; x<w; x++,pos+=4) { r+=data[pos+1]; g+=data[pos+2]; b+=data[pos+3]; }
				rows[y] = new Color(r/(255f*w),g/(255f*w),b/(255f*w));
			}
			ramps.Add(rows);
		}
		if (ramps.Count == 0 || _viewport == null) return false;
		foreach (Node child in _viewport.GetChildren()) child.QueueFree();
		int lines = _twoLines ? 2 : 1;
		for (int line = 0; line < lines; line++)
		{
			int band = Height / lines;
			using var mask = image.GetRegion(new Rect2I(0, line * band, Width, band));
			var ink = mask.GetUsedRect();
			if (!ink.HasArea()) continue;
			var rows = ramps[Mathf.Min(line, ramps.Count - 1)];
			using var strip = Image.CreateEmpty(1, rows.Length, false, Image.Format.Rgba8);
			for (int i = 0; i < rows.Length; i++) strip.SetPixel(0, i, rows[i]);
			// Uniform scaling in physical panel space compensates for non-square UVs.
			float correction = Width / (Height * aspect);
			float scale = Mathf.Min(Width * .93f / (ink.Size.X * correction), band * .79f / ink.Size.Y);
			var size = new Vector2(ink.Size.X * correction, ink.Size.Y) * scale;
			float center = lines == 1 ? Height * .5f : Height * (line == 0 ? .285f : .715f);
			var material = new ShaderMaterial { Shader = LetterShader };
			material.SetShaderParameter("ramp", ImageTexture.CreateFromImage(strip));
			material.SetShaderParameter("ink_rect", new Vector4(
				(float)ink.Position.X / Width, (float)ink.Position.Y / band,
				(float)ink.Size.X / Width, (float)ink.Size.Y / band));
			material.SetShaderParameter("edge", Mathf.Min(.028f, .013f * ink.Size.Y / ink.Size.X));
			var rect = new TextureRect
			{
				Texture = ImageTexture.CreateFromImage(mask), Material = material,
				TextureFilter = CanvasItem.TextureFilterEnum.Linear,
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				Size = size * 1.12f,
				Position = new Vector2(Width * .5f, center) - size * .56f
			};
			_viewport.AddChild(rect);
		}
		_viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		return true;
	}

	private float PanelAspect()
	{
		float total = 0;
		foreach (var (node, index) in Targets)
		{
			if (!IsInstanceValid(node) || node.Mesh == null) continue;
			using var arrays = node.Mesh.SurfaceGetArrays(index);
			var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
			var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
			if (uv.Length != vertices.Length || uv.Length < 3) continue;
			float width = 0, height = 0;
			for (int i = 1; i < uv.Length; i++)
			{
				var delta = uv[i] - uv[0];
				float length = vertices[i].DistanceTo(vertices[0]);
				if (Mathf.Abs(delta.X) > .8f && Mathf.Abs(delta.Y) < .02f) width = length / Mathf.Abs(delta.X);
				if (Mathf.Abs(delta.Y) > .8f && Mathf.Abs(delta.X) < .02f) height = length / Mathf.Abs(delta.Y);
			}
			if (width <= 0 || height <= 0) return (float)Width / Height;
			total += width / height;
		}
		return total is > .25f and < 10f ? total : (float)Width / Height;
	}

	private void CaptureAndApply()
	{
		if ( _viewport == null )
		{
			QueueFree();
			return;
		}

		var vpTexture = _viewport.GetTexture();
		var image = vpTexture?.GetImage();
		if (!_styled && image != null && !image.IsEmpty() && ShadeSign(image, PanelAspect()))
		{
			_styled = true;
			image.Dispose();
			return;
		}

		_viewport.QueueFree();
		_viewport = null;

		if ( image == null || image.IsEmpty() )
		{
			GD.PrintErr( $"[SignTextRenderer] Empty viewport image for '{Text}'" );
			QueueFree();
			return;
		}


		// FixAlphaEdges takes tens of milliseconds per panel: keep it off the frame.
		int count = SplitAcrossTargets ? Targets.Count : 1, targets = Targets.Count;
		var style = StyleData;
		_finishing = Task.Run( () =>
		{
			// The board spans the whole sign, so it goes on before the panels are cut.
			image = OnBoard( image, style );
			var panels = new Image[count];
			for (int i = 0; i < count; i++)
				panels[i] = SliceImageForTarget( image, i, targets );
			foreach (var panel in panels)
			{
				panel.FixAlphaEdges();
				panel.GenerateMipmaps();
			}
			return panels;
		} );
	}

	// Theme Park World signs carry the board their letters are painted on.
	private static Image OnBoard( Image letters, byte[]? style )
	{
		if ( style == null || OpenTP.Files.SgnFile.DecodeBackground( style ) is not { } picture )
			return letters;
		var board = Image.CreateFromData( picture.Width, picture.Height, false, Image.Format.Rgba8, picture.Data );
		board.Resize( letters.GetWidth(), letters.GetHeight(), Image.Interpolation.Lanczos );
		if ( letters.GetFormat() != Image.Format.Rgba8 )
			letters.Convert( Image.Format.Rgba8 );
		board.BlendRect( letters, new Rect2I( Vector2I.Zero, letters.GetSize() ), Vector2I.Zero );
		letters.Dispose();
		return board;
	}

	private void Publish()
	{
		if (!_finishing!.IsCompletedSuccessfully)
		{
			GD.PrintErr( $"[SignTextRenderer] Could not finish '{Text}': {_finishing.Exception?.GetBaseException().Message}" );
			QueueFree();
			return;
		}
		var panels = _finishing.Result;
		var textures = new ImageTexture[panels.Length];
		for (int i = 0; i < panels.Length; i++)
		{
			textures[i] = ImageTexture.CreateFromImage( panels[i] );
			panels[i].Dispose();
		}
		Rendered[_cacheKey] = textures;
		Apply( textures );
	}

	private void Apply( ImageTexture[] textures )
	{
		for ( int i = 0; i < Targets.Count; i++ )
		{
			var (mesh, surfaceIndex) = Targets[i];
			if ( !IsInstanceValid( mesh ) )
				continue;

			if ( mesh.GetActiveMaterial( surfaceIndex ) is not ShaderMaterial mat ) continue;
			mat.Shader = SurfaceShader;
			mat.SetShaderParameter( "Color", textures[Mathf.Min( i, textures.Length - 1 )] );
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
