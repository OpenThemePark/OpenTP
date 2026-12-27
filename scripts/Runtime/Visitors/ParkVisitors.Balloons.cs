using Godot;
using OpenTP.Simulation.Visitors;

public sealed partial class ParkVisitors
{
	private Sheet? _balloons;
	private int _balloonPhase;
	private float _balloonFraction;

	private void LoadBalloonSheet()
	{
		const string asset = "esprites.wad/Generic/Balloons/Spr_bl";
		var fs = OpenTP.Common.GlobalNamespace.FileSystem;
		if ( !fs.FileExists( asset + ".esp" ) || !fs.FileExists( asset + ".tpc" ) ) return;
		var pixels = new OpenTP.TPCFile( new System.IO.MemoryStream( fs.ReadAllBytes( asset + ".tpc" ) ) );
		var clips = new OpenTP.ESPFile( new System.IO.MemoryStream( fs.ReadAllBytes( asset + ".esp" ) ) );
		if ( clips.Animations.Count < 4 ) return;
		for ( int i = 0; i < 4; i++ )
			if ( clips.Animations[i].FramesPerDirection != 2 || clips.Animations[i].FirstFrame + 2 > pixels.Frames.Count )
				return;
		_balloons = new Sheet( pixels, pixels, clips );
	}

	private void DrawBalloon( NativeVisitor visitor, Body body, bool running )
	{
		if ( visitor.Balloon is not { } held || _balloons == null )
		{
			if ( body.Balloon != null )
			{
				body.Balloon.QueueFree();
				body.Balloon = null;
				body.BalloonTrail = null;
			}
			return;
		}
		if ( body.Balloon == null )
		{
			body.Balloon = new Sprite3D
			{
				Name = "balloon", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
				TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
				AlphaCut = SpriteBase3D.AlphaCutMode.Discard,
				Shaded = false, Centered = false, PixelSize = PixelSize,
			};
			body.Node.AddChild( body.Balloon );
		}
		var sprite = body.Balloon;
		sprite.Visible = true;
		// 009b0f14 repeats step zero. The second image belongs to release.
		var frame = _balloons.Frame( false, _balloons.Animation( held.Colour ).FirstFrame );
		sprite.Texture = frame.Texture;
		sprite.Offset = new Vector2( frame.X, -(frame.Y + frame.Height) );

		// 0060aea1, 0060b0d0 and 00613c90: evaluate the walker again
		// 0.35 of a turn earlier and retain the preceding horizontal sample.
		var movement = World( visitor.Walker.Position ) - World( visitor.PreviousPosition );
		var lag = movement * -0.35f;
		var target = body.Node.GlobalPosition + _level.GlobalBasis * lag;
		var previous = body.BalloonTrail ?? target;
		sprite.GlobalPosition = new Vector3( previous.X, body.Node.GlobalPosition.Y +
			NativeBalloon.Height( visitor.Id, _balloonPhase, lag.X, lag.Z ), previous.Z );
		if ( !running ) return;
		body.BalloonTrail = target;
		// 0060b16c..0060b1ae advances the shared phase per visible balloon.
		if ( _balloonFraction >= 1f )
		{
			_balloonFraction = 0;
			_balloonPhase = (_balloonPhase + 1) % 20;
		}
		else _balloonFraction += 0.1f;
	}
}
