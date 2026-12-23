using System.Collections.Generic;
using Godot;

/// <summary>
/// A single line of text drawn with one of the original bitmap fonts
/// (Language/&lt;language&gt;/*.bf4), with a drop shadow.
/// </summary>
public sealed partial class Bf4Label : Control
{
	private readonly record struct Glyph( ImageTexture? Texture, Vector2 Offset, int Advance );

	private readonly Dictionary<char, Glyph> _glyphs = new();
	private string _text = "";
	private Color _colour = Colors.White;

	/// <summary>Screen pixels per font pixel.</summary>
	public float PixelScale { get; set; } = 1f;
	public Color ShadowColour { get; set; } = Colors.Transparent;
	/// <summary>Shadow displacement in screen pixels.</summary>
	public Vector2 ShadowOffset { get; set; }

	public string Text => _text;
	public Color TextColour => _colour;
	public bool HasFont => _glyphs.Count > 0;

	public void SetFont( string fontName, GameLanguage language )
	{
		_glyphs.Clear();
		string path = $"Language/{UiText.LangFolder( language )}/{fontName}.bf4";
		try
		{
			var bytes = OpenTP.Common.GlobalNamespace.FileSystem.ReadAllBytes( path );
			foreach ( var glyph in new OpenTP.BF4File( new System.IO.MemoryStream( bytes ) ).Glyphs )
				_glyphs[(char)glyph.CharacterCode] = new Glyph( Texture( glyph ),
					new Vector2( (sbyte)glyph.OffsetX, (sbyte)glyph.OffsetY ), glyph.Advance );
		}
		catch ( System.Exception ex )
		{
			GD.PushWarning( $"[Bf4Label] {path}: {ex.Message}" );
		}
		Refresh();
	}

	public void SetText( string text, Color colour )
	{
		if ( text == _text && colour == _colour )
			return;
		_text = text;
		_colour = colour;
		Refresh();
	}

	private void Refresh()
	{
		float width = 0, height = 0;
		foreach ( char c in _text )
		{
			if ( !_glyphs.TryGetValue( c, out var glyph ) )
				continue;
			width += glyph.Advance;
			if ( glyph.Texture != null )
				height = Mathf.Max( height, glyph.Offset.Y + glyph.Texture.GetHeight() );
		}
		CustomMinimumSize = new Vector2( width, height ) * PixelScale;
		QueueRedraw();
	}

	public override void _Draw()
	{
		DrawLine( ShadowOffset, ShadowColour );
		DrawLine( Vector2.Zero, _colour );
	}

	private void DrawLine( Vector2 origin, Color colour )
	{
		if ( colour.A <= 0 )
			return;
		float pen = 0;
		foreach ( char c in _text )
		{
			if ( !_glyphs.TryGetValue( c, out var glyph ) )
				continue;
			if ( glyph.Texture != null )
			{
				var position = origin + new Vector2( pen + glyph.Offset.X, glyph.Offset.Y ) * PixelScale;
				DrawTextureRect( glyph.Texture,
					new Rect2( position, glyph.Texture.GetSize() * PixelScale ), false, colour );
			}
			pen += glyph.Advance;
		}
	}

	private static ImageTexture? Texture( OpenTP.BF4Glyph glyph )
	{
		if ( glyph.Width == 0 || glyph.Height == 0 )
			return null;
		var alpha = OpenTP.BF4File.DecodeAlpha( glyph );
		var rgba = new byte[alpha.Length * 4];
		for ( int i = 0; i < alpha.Length; i++ )
		{
			rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = 255;
			rgba[i * 4 + 3] = alpha[i];
		}
		return ImageTexture.CreateFromImage(
			Image.CreateFromData( glyph.Width, glyph.Height, false, Image.Format.Rgba8, rgba ) );
	}
}
