using ImGuiNET;
using System.Numerics;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;
using System.Runtime.InteropServices;
using Veldrid;

namespace OpenTWI.ModKit;

[HandlesExtension( ".TPC" )]
[HandlesExtension( ".FPC" )]
internal class SpriteViewer : IFileViewer
{
	private TPCFile tpcFile;
	private int currentFrame = 0;

	private Texture? texture;
	private TextureView? textureView;
	private nint imguiPtr;

	public SpriteViewer( string fileName )
	{
		tpcFile = new TPCFile( fileName );
		UploadFrame( currentFrame );
	}

	private void UploadFrame( int frameIndex )
	{
		if ( frameIndex < 0 || frameIndex >= tpcFile.Frames.Count )
			return;

		var frame = tpcFile.Frames[frameIndex];
		var rgba = tpcFile.DecodeFrame( frameIndex );

		var device = Editor.Instance.graphicsDevice;

		texture?.Dispose();
		textureView?.Dispose();

		var desc = TextureDescription.Texture2D(
			(uint)frame.Width, (uint)frame.Height,
			1, 1,
			PixelFormat.R8_G8_B8_A8_UNorm,
			TextureUsage.Sampled
		);
		texture = device.ResourceFactory.CreateTexture( desc );

		var ptr = Marshal.AllocHGlobal( rgba.Length );
		Marshal.Copy( rgba, 0, ptr, rgba.Length );
		device.UpdateTexture( texture, ptr, (uint)rgba.Length, 0, 0, 0,
			(uint)frame.Width, (uint)frame.Height, 1, 0, 0 );
		Marshal.FreeHGlobal( ptr );

		textureView = device.ResourceFactory.CreateTextureView( texture );
		imguiPtr = Editor.Instance.imguiRenderer.GetOrCreateImGuiBinding(
			device.ResourceFactory, textureView );
	}

	public void DrawPreview()
	{
		ImGui.Text( $"Sprite: {tpcFile.Cols}×{tpcFile.Rows} grid, {tpcFile.Frames.Count} frames" );

		if ( tpcFile.Frames.Count > 1 )
		{
			int f = currentFrame;
			if ( ImGui.SliderInt( "Frame", ref f, 0, tpcFile.Frames.Count - 1 ) && f != currentFrame )
			{
				currentFrame = f;
				UploadFrame( currentFrame );
			}
		}

		if ( imguiPtr != IntPtr.Zero )
		{
			var frame = tpcFile.Frames[currentFrame];
			ImGui.Image( imguiPtr, new Vector2( frame.Width * 3, frame.Height * 3 ) );

			ImGui.Text( $"Size: {frame.Width}×{frame.Height}" );
			ImGui.Text( $"Center: ({frame.CenterX},{frame.CenterY})" );
			ImGui.Text( $"Offset: ({frame.DrawOffsetX},{frame.DrawOffsetY})" );
		}

		// Palette preview (8×32 grid)
		ImGui.Separator();
		ImGui.Text( "Palette" );
		for ( int i = 0; i < 256; i++ )
		{
			var (r, g, b, a) = tpcFile.Palette[i];
			var col = new Vector4( r / 255f, g / 255f, b / 255f, a / 255f );
			ImGui.ColorButton( $"##pal{i}", col,
				ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoBorder,
				new Vector2( 8, 8 ) );
			if ( (i + 1) % 32 != 0 ) ImGui.SameLine( 0, 1 );
		}
	}

	public TextureView? GetIcon() => textureView;
}
