using Godot;

/// <summary>
/// Cycles through a list of textures on specific surfaces of a target MeshInstance3D.
/// Used for texture-swap animations (e.g. waterm.MD2 — watr01→watr02→...→watr06).
///
/// Attach as a child of the target MeshInstance3D.  LevelLoader sets properties before AddChild.
/// </summary>
public partial class TextureSwapAnimator : Node
{
	/// <summary>The mesh whose surfaces are animated.</summary>
	public MeshInstance3D? Target { get; set; }

	/// <summary>Surface indices that receive the cycling texture.</summary>
	public int[] SurfaceIndices { get; set; } = System.Array.Empty<int>();

	/// <summary>Ordered texture frames to cycle through.</summary>
	public ImageTexture[] Frames { get; set; } = System.Array.Empty<ImageTexture>();

	/// <summary>Duration of each frame in milliseconds.</summary>
	public int FrameDurationMs { get; set; } = 50;

	/// <summary>Whether the animation is currently advancing.</summary>
	public bool IsPlaying { get; set; } = true;

	/// <summary>Global playback multiplier. Values above 1 run faster.</summary>
	public float PlaybackSpeedMultiplier { get; set; } = 1.0f;

	private double _elapsed;
	private int    _current;

	public override void _Ready()
	{
		ApplyFrame( 0 );
	}

	public override void _Process( double delta )
	{
		if ( !IsPlaying || Target == null || Frames.Length == 0 ) return;

		double speed = System.Math.Max( 0.01, PlaybackSpeedMultiplier );
		_elapsed += delta * 1000.0 * speed;
		double frameDurationMs = System.Math.Max( 1, FrameDurationMs );
		if ( _elapsed < frameDurationMs ) return;

		int stepsToAdvance = (int)System.Math.Floor( _elapsed / frameDurationMs );
		_elapsed -= stepsToAdvance * frameDurationMs;
		_current = ( _current + stepsToAdvance ) % Frames.Length;
		ApplyFrame( _current );

		if ( HasMeta( "dbg_anim_current_frame" ) )
			SetMeta( "dbg_anim_current_frame", _current );
	}

	private void ApplyFrame( int idx )
	{
		if ( Target == null || idx >= Frames.Length ) return;
		var tex = Frames[idx];
		foreach ( var s in SurfaceIndices )
		{
			if ( Target.GetSurfaceOverrideMaterial( s ) is ShaderMaterial mat )
				SurfaceMaterials.SetTexture( mat, tex );
		}
	}
}
