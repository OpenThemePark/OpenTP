using Godot;

/// <summary>
/// Billboard sprite that displays frames from a TPC sprite sheet, or from its FPC twin
/// (the same frames at eye level) while the camcorder is the camera.
/// Load via <see cref="LoadFromBytes"/> or <see cref="LoadFromVfs"/>.
/// Call <see cref="SetFrame"/> to switch the displayed frame.
/// </summary>
public partial class TpiSpriteNode : Node3D
{
	private const float PixelScale = 0.1f;

	private (ImageTexture[] Textures, OpenTP.TPCFrame[] Meta) _above = ([], []), _eyeLevel = ([], []);
	private bool _firstPerson;
	private int _frame;
	private MeshInstance3D? _quad;
	private StandardMaterial3D? _mat;

	public int FrameCount => _above.Textures.Length;

	private (ImageTexture[] Textures, OpenTP.TPCFrame[] Meta) View
		=> _firstPerson && _eyeLevel.Textures.Length > 0 ? _eyeLevel : _above;

	public override void _Process( double delta )
	{
		var firstPerson = GetViewport().GetCamera3D() is CamcorderCamera;
		if ( firstPerson == _firstPerson )
			return;
		_firstPerson = firstPerson;
		SetFrame( _frame );
	}

	/// <summary>Load directly from raw TPC bytes.</summary>
	public void LoadFromBytes( byte[] tpcBytes, byte[]? fpcBytes = null )
	{
		DisposeFrames();
		using var stream = new System.IO.MemoryStream( tpcBytes );
		var tpc = new OpenTP.TPCFile( stream );
		_above = BuildFrameTextures( tpc );
		if ( fpcBytes != null && fpcBytes.Length > 0 )
		{
			using var fpcStream = new System.IO.MemoryStream( fpcBytes );
			_eyeLevel = BuildFrameTextures( new OpenTP.TPCFile( fpcStream ) );
		}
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
		var (frames, meta) = View;
		if ( _mat == null || index < 0 || index >= frames.Length ) return;
		_frame = index;
		_mat.AlbedoTexture = frames[index];

		if ( _quad?.Mesh is QuadMesh qm )
		{
			var frame = meta[index];
			qm.Size = new Vector2( frame.Width * PixelScale, frame.Height * PixelScale );

			// TPC draw offsets place the sprite bitmap relative to its world pivot.
			// Move the quad so the character's feet/origin stay stable across frames.
			float centerX = (frame.DrawOffsetX + frame.Width * 0.5f) * PixelScale;
			float centerY = (-frame.DrawOffsetY - frame.Height * 0.5f) * PixelScale;
			_quad.Position = new Vector3( centerX, centerY, 0f );
		}
	}

	private static (ImageTexture[] Textures, OpenTP.TPCFrame[] Meta) BuildFrameTextures( OpenTP.TPCFile sheet )
	{
		var textures = new ImageTexture[sheet.Frames.Count];
		var meta = new OpenTP.TPCFrame[sheet.Frames.Count];
		for ( int i = 0; i < sheet.Frames.Count; i++ )
		{
			var frame = meta[i] = sheet.Frames[i];
			if ( frame.Width == 0 || frame.Height == 0 )
			{
				textures[i] = new ImageTexture();
				continue;
			}

			var image = Image.CreateFromData( frame.Width, frame.Height, false, Image.Format.Rgba8, sheet.DecodeFrame( i ) );
			textures[i] = ImageTexture.CreateFromImage( image );
		}

		return (textures, meta);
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
		foreach ( var view in new[] { _above, _eyeLevel } )
			foreach ( var t in view.Textures )
				t?.Dispose();
		_above = _eyeLevel = ([], []);
	}

	public override void _ExitTree()
	{
		DisposeFrames();
		_mat?.Dispose();
	}
}
