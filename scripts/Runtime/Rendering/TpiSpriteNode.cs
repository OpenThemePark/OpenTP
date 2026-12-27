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
	private bool _mirrored;
	private float _phase;
	private OpenTP.ESPFile? _animations;

	// 004e4774 initializes the frame period. 005d10f0 changes it while walking.
	internal int FrameMilliseconds { get; set; } = 62;
	internal Vector3 Heading { get; set; } = Vector3.Back;
	public int AnimationId { get; private set; } = -1;
	public int FrameIndex => _frame;
	public bool EyeLevel => _firstPerson && (uint)_frame < (uint)_eyeLevel.Textures.Length;
	private MeshInstance3D? _quad;
	private StandardMaterial3D? _mat;

	public int FrameCount => _above.Textures.Length;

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
		_animations = null;
		AnimationId = -1;
		_mirrored = false;
		Heading = Vector3.Back;
		FrameMilliseconds = 62;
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
		LoadFromBytes( tpcBytes, ReadCompanion( fs, vfsPath, ".fpc" ) );
		if ( ReadCompanion( fs, vfsPath, ".esp" ) is not { Length: >= 0x10e } bytes )
			return;
		using var stream = new System.IO.MemoryStream( bytes );
		_animations = new OpenTP.ESPFile( stream );
		// ESP 0 is the standing pose. TPC frame zero can belong to a work cycle.
		Animate( 0, 0, 0, false );
	}

	// An ESP record describes first frame, frames per direction, then number of views.
	// Five views cover eight headings by reflecting the three left profiles.
	internal void Animate( int id, int sector, float delta, bool holdEachPose )
	{
		if ( _animations == null ) return;
		OpenTP.ESPFile.Animation Clip( int key ) =>
			(uint)key < (uint)_animations.Animations.Count ? _animations.Animations[key] : default;
		var clip = Clip( id );
		if ( clip.Length == 0 || clip.FirstFrame + clip.Length > FrameCount )
		{
			id = 0;
			clip = Clip( id );
			if ( clip.Length == 0 || clip.FirstFrame + clip.Length > FrameCount ) return;
		}

		if ( AnimationId != id )
		{
			AnimationId = id;
			_phase = 0;
		}
		else if ( id != 0 )
		{
			int duration = System.Math.Max( 1, FrameMilliseconds ) * (holdEachPose ? 2 : 1);
			_phase = (_phase + delta * 1000 / duration) % clip.FramesPerDirection;
		}

		int side = System.Math.Min( System.Math.Abs( sector ), System.Math.Max( 1, clip.Directions ) - 1 );
		int index = clip.FirstFrame + side * clip.FramesPerDirection + (int)_phase;
		bool mirrored = sector is < 0 and > -4;
		if ( index == _frame && mirrored == _mirrored ) return;
		_mirrored = mirrored;
		SetFrame( index );
	}

	public void SetFrame( int index )
	{
		if ( _mat == null || (uint)index >= (uint)FrameCount ) return;
		_frame = index;
		// A few FPC sheets are shorter than the TPC (e.g. Jungle SPR_EX).
		// Keep the current pose from the park view if its eye-level twin is absent.
		var (frames, meta) = EyeLevel ? _eyeLevel : _above;
		_mat.AlbedoTexture = frames[index];
		_mat.Uv1Scale = _mirrored ? new Vector3( -1, 1, 1 ) : Vector3.One;
		_mat.Uv1Offset = _mirrored ? Vector3.Right : Vector3.Zero;

		if ( _quad?.Mesh is QuadMesh qm )
		{
			var frame = meta[index];
			qm.Size = new Vector2( frame.Width * PixelScale, frame.Height * PixelScale );

			// TPC draw offsets place the sprite bitmap relative to its world pivot.
			// Move the quad so the character's feet/origin stay stable across frames.
			float centerX = (frame.DrawOffsetX + frame.Width * 0.5f) * PixelScale;
			float centerY = (-frame.DrawOffsetY - frame.Height * 0.5f) * PixelScale;
			// A mesh-local offset follows the billboard, including in the camcorder.
			qm.CenterOffset = new Vector3( _mirrored ? -centerX : centerX, centerY, 0f );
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

	private static byte[]? ReadCompanion( OpenTP.BaseFileSystem fs, string tpcPath, string extension )
	{
		var directory = System.IO.Path.GetDirectoryName( tpcPath )?.Replace( '\\', '/' ) ?? string.Empty;
		var stem = System.IO.Path.GetFileNameWithoutExtension( tpcPath );
		foreach ( string ext in new[] { extension, extension.ToUpperInvariant() } )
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
