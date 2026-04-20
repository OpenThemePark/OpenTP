using Godot;

/// <summary>
/// Billboard sprite that displays frames from a TPC sprite sheet.
/// Load via <see cref="LoadFromBytes"/> or <see cref="LoadFromVfs"/>.
/// Call <see cref="SetFrame"/> to switch the displayed frame.
/// </summary>
public partial class TpiSpriteNode : Node3D
{
	private const float PixelScale = 0.1f;

	private ImageTexture[] _frames = System.Array.Empty<ImageTexture>();
	private OpenTP.TPCFrame[] _frameMeta = System.Array.Empty<OpenTP.TPCFrame>();
	private MeshInstance3D? _quad;
	private StandardMaterial3D? _mat;

	public int FrameCount => _frames.Length;

	/// <summary>Load directly from raw TPC bytes.</summary>
	public void LoadFromBytes( byte[] tpcBytes, byte[]? fpcBytes = null )
	{
		DisposeFrames();
		using var stream = new System.IO.MemoryStream( tpcBytes );
		var tpc = new OpenTP.TPCFile( stream );
		OpenTP.TPCFile? fpc = null;
		if ( fpcBytes != null && fpcBytes.Length > 0 )
		{
			using var fpcStream = new System.IO.MemoryStream( fpcBytes );
			fpc = new OpenTP.TPCFile( fpcStream );
		}
		BuildFrameTextures( tpc, fpc );
		EnsureQuad();
		SetFrame( 0 );
	}

	/// <summary>Load from VFS path (e.g. "esprites/Generic/Guards/Spr_gu.tpc").</summary>
	public void LoadFromVfs( string vfsPath )
	{
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( vfsPath ) )
		{
			GD.PrintErr( $"[TpiSpriteNode] Not found: {vfsPath}" );
			return;
		}

		byte[] tpcBytes = fs.ReadAllBytes( vfsPath );
		byte[]? fpcBytes = TryReadCompanionFpc( fs, vfsPath );
		LoadFromBytes( tpcBytes, fpcBytes );
	}

	public void SetFrame( int index )
	{
		if ( _mat == null || index < 0 || index >= _frames.Length ) return;
		_mat.AlbedoTexture = _frames[index];

		if ( _quad?.Mesh is QuadMesh qm )
		{
			var frame = _frameMeta[index];
			qm.Size = new Vector2( frame.Width * PixelScale, frame.Height * PixelScale );

			// TPC draw offsets place the sprite bitmap relative to its world pivot.
			// Move the quad so the character's feet/origin stay stable across frames.
			float centerX = (frame.DrawOffsetX + frame.Width * 0.5f) * PixelScale;
			float centerY = (-frame.DrawOffsetY - frame.Height * 0.5f) * PixelScale;
			_quad.Position = new Vector3( centerX, centerY, 0f );
		}
	}

	private void BuildFrameTextures( OpenTP.TPCFile tpc, OpenTP.TPCFile? fpc )
	{
		_frames = new ImageTexture[tpc.Frames.Count];
		_frameMeta = new OpenTP.TPCFrame[tpc.Frames.Count];
		for ( int i = 0; i < tpc.Frames.Count; i++ )
		{
			var frame = tpc.Frames[i];
			_frameMeta[i] = frame;
			if ( frame.Width == 0 || frame.Height == 0 )
			{
				_frames[i] = new ImageTexture();
				continue;
			}
			var rgba = tpc.DecodeCompositeFrame( i, fpc, out var compositeFrame );
			_frameMeta[i] = compositeFrame;
			var img = Image.CreateFromData( compositeFrame.Width, compositeFrame.Height, false, Image.Format.Rgba8, rgba );
			_frames[i] = ImageTexture.CreateFromImage( img );
		}
	}

	private static byte[]? TryReadCompanionFpc( OpenTP.BaseFileSystem fs, string tpcPath )
	{
		var directory = System.IO.Path.GetDirectoryName( tpcPath )?.Replace( '\\', '/' ) ?? string.Empty;
		var stem = System.IO.Path.GetFileNameWithoutExtension( tpcPath );
		foreach ( string ext in new[] { ".fpc", ".FPC" } )
		{
			string candidate = string.IsNullOrEmpty( directory ) ? stem + ext : directory + "/" + stem + ext;
			if ( fs.FileExists( candidate ) )
				return fs.ReadAllBytes( candidate );
		}

		return null;
	}

	private void EnsureQuad()
	{
		if ( _quad != null && GodotObject.IsInstanceValid( _quad ) )
			return;

		_mat = new StandardMaterial3D
		{
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
			TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
		};

		_quad = new MeshInstance3D
		{
			Mesh = new QuadMesh(),
			MaterialOverride = _mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild( _quad );
	}

	private void DisposeFrames()
	{
		foreach ( var t in _frames )
			if ( t != null && GodotObject.IsInstanceValid( t ) ) t.Free();
		_frames = System.Array.Empty<ImageTexture>();
		_frameMeta = System.Array.Empty<OpenTP.TPCFrame>();
	}

	public override void _ExitTree()
	{
		DisposeFrames();
		if ( _mat != null && GodotObject.IsInstanceValid( _mat ) ) _mat.Free();
	}
}
