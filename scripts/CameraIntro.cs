using Godot;
using System.Collections.Generic;

/// <summary>
/// Plays the wIntro camera flyover sequence.
/// Reads Camera.hmp for start/end world positions, loads picture1-6.fsh as
/// fullscreen overlays, then animates the Camera3D along the path.
/// When done, frees itself and re-enables ParkCamera input.
/// </summary>
public partial class CameraIntro : Node
{
	private const string CameraWadBase = "levels/wIntro/obstacles/Camera.wad";
	private const float  IntroDuration = 30f;   // seconds for the full flyover
	private const float  PicDuration   = IntroDuration / 6f; // ~5s per picture

	private Camera3D  _camera   = null!;
	private Tween?    _tween;

	// CanvasLayer overlay
	private CanvasLayer  _canvas  = null!;
	private ColorRect    _bg      = null!;
	private TextureRect  _picRect = null!;

	private readonly List<ImageTexture> _pictures = new();
	private int _picIndex = 0;
	private double _picTimer = 0;

	public void Play( Camera3D camera )
	{
		_camera = camera;

		// Parse Camera.hmp ────────────────────────────────────────────────────
		var (startPos, endPos) = ReadCameraPath();
		GD.Print( $"[CameraIntro] Path start={startPos}  end={endPos}" );

		// Load pictures ───────────────────────────────────────────────────────
		for ( int i = 1; i <= 6; i++ )
		{
			var path = $"/textures/picture{i}.fsh";
			var tex  = TpiLoader.LoadTexture( path );
			if ( tex != null )
				_pictures.Add( tex );
			else
				GD.PrintErr( $"[CameraIntro] Missing {path}" );
		}
		GD.Print( $"[CameraIntro] Loaded {_pictures.Count}/6 pictures" );

		// Build overlay UI ────────────────────────────────────────────────────
		_canvas = new CanvasLayer { Layer = 10 };
		AddChild( _canvas );

		_bg = new ColorRect
		{
			Color            = new Color( 0, 0, 0, 0 ),
			AnchorsPreset    = (int)Control.LayoutPreset.FullRect,
			MouseFilter      = Control.MouseFilterEnum.Ignore,
		};
		_canvas.AddChild( _bg );

		_picRect = new TextureRect
		{
			AnchorsPreset    = (int)Control.LayoutPreset.FullRect,
			ExpandMode       = TextureRect.ExpandModeEnum.FitWidthProportional,
			StretchMode      = TextureRect.StretchModeEnum.KeepAspectCentered,
			MouseFilter      = Control.MouseFilterEnum.Ignore,
			Modulate         = new Color( 1, 1, 1, 0 ),
		};
		_canvas.AddChild( _picRect );

		// Position / orient camera ────────────────────────────────────────────
		// Disable ParkCamera controls for the duration
		_camera.ProcessMode = ProcessModeEnum.Disabled;

		_camera.Position = startPos;
		// Look along the path direction; fall back gracefully if degenerate
		var dir = (endPos - startPos);
		if ( dir.LengthSquared() > 0.001f )
			_camera.LookAt( endPos, Vector3.Up );

		// Tween camera position ───────────────────────────────────────────────
		_tween = CreateTween();
		_tween.TweenProperty( _camera, "position", endPos, IntroDuration )
			  .SetTrans( Tween.TransitionType.Linear );
		_tween.TweenCallback( Callable.From( OnIntroFinished ) );

		// Show first picture immediately
		ShowPicture( 0 );
	}

	public override void _Process( double delta )
	{
		if ( _pictures.Count == 0 ) return;

		_picTimer += delta;
		int newIdx = (int)( _picTimer / PicDuration );
		if ( newIdx != _picIndex && newIdx < _pictures.Count )
			ShowPicture( newIdx );

		// Allow Skip with Space or Enter
		if ( Input.IsActionJustPressed( "ui_accept" ) )
			OnIntroFinished();
	}

	private void ShowPicture( int index )
	{
		_picIndex    = index;
		_picRect.Texture = _pictures[index];

		// Fade picture in
		var t = CreateTween();
		t.TweenProperty( _picRect, "modulate:a", 1.0f, 0.5f );
		// Also fade out black bg so terrain is visible behind later pictures
		t.Parallel().TweenProperty( _bg, "color:a", 0.0f, 1.0f );
	}

	private void OnIntroFinished()
	{
		// Prevent double-call (skip vs tween end)
		if ( !IsInsideTree() ) return;

		// Fade out overlay
		var t = CreateTween();
		t.TweenProperty( _picRect, "modulate:a", 0.0f, 0.5f );
		t.TweenCallback( Callable.From( () =>
		{
			// Re-enable ParkCamera
			_camera.ProcessMode = ProcessModeEnum.Inherit;
			QueueFree();
		} ) );
	}

	// ── Camera.hmp parser ─────────────────────────────────────────────────────
	// Layout: fixed 0x18-byte header, then 6× float32 at 0x18.
	// Interpret as two 3D positions in TPI space; convert to Godot (x, y, -z).
	private static (Vector3 start, Vector3 end) ReadCameraPath()
	{
		var fallbackStart = new Vector3( 245.8f,  50.2f, -139.0f );
		var fallbackEnd   = new Vector3( 753.8f, 276.5f, -860.6f );

		var fs = (OpenTPW.BaseFileSystem)OpenTPW.Common.GlobalNamespace.FileSystem;
		var hmpPath = $"{CameraWadBase}/Camera.hmp";
		if ( !fs.FileExists( hmpPath ) )
		{
			GD.PrintErr( $"[CameraIntro] {hmpPath} not found — using fallback positions" );
			return (fallbackStart, fallbackEnd);
		}

		try
		{
			var data = fs.ReadAllBytes( hmpPath );
			if ( data.Length < 0x30 )
				return (fallbackStart, fallbackEnd);

			float ReadF32( int offset ) =>
				System.BitConverter.ToSingle( data, offset );

			// TPI coords → Godot: (x, y, -z)
			var start = new Vector3(  ReadF32( 0x18 ),  ReadF32( 0x1C ), -ReadF32( 0x20 ) );
			var end   = new Vector3(  ReadF32( 0x24 ),  ReadF32( 0x28 ), -ReadF32( 0x2C ) );
			return (start, end);
		}
		catch ( System.Exception ex )
		{
			GD.PrintErr( $"[CameraIntro] HMP parse error: {ex.Message}" );
			return (fallbackStart, fallbackEnd);
		}
	}
}
