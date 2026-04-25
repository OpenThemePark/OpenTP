using Godot;
using System;

public partial class LevelLoader
{
	private static readonly System.Collections.Generic.Dictionary<int, ShowcaseAnimConfig> ShowcaseAnimByMode = new()
	{
		[0] = new ShowcaseAnimConfig( 0x0ED6, 0.7f, -0.35f, 4.5f, new Vector2( 6f, -10f ) ),
		[1] = new ShowcaseAnimConfig( 0x0706, 0.7f, -0.60f, 4.8f, new Vector2( 7f, -11f ) ),
		[2] = new ShowcaseAnimConfig( 0x0AEE, 1.0f, 0.25f, 4.6f, new Vector2( -7f, -10f ) ),
		[3] = new ShowcaseAnimConfig( 0x12BE, 0.7f, 0.55f, 4.7f, new Vector2( -6f, -12f ) ),
	};

	private bool _showcaseAnimStarted;

	public async void PlayShowcaseAnim( int gameMode, ParkCamera? parkCamera )
	{
		if ( _showcaseAnimStarted )
			return;
		if ( !ShowcaseAnimByMode.TryGetValue( gameMode, out var config ) )
			return;

		var rideRoot = FindShowcaseRideBySamId( config.TileId );
		if ( rideRoot == null )
		{
			GD.Print( $"[LevelLoader] ShowcaseAnim: no ride with SAM/tile id 0x{config.TileId:X} for mode {gameMode}" );
			return;
		}

		_showcaseAnimStarted = true;
		var savedView = parkCamera?.CaptureViewState();
		if ( parkCamera != null )
			parkCamera.SetShowcaseView( rideRoot.GlobalPosition, config.YawRadians, config.Zoom, config.PlanarOffset );

		var restorePlayback = TriggerShowcaseAnimation( rideRoot, config.SpeedScale );
		double durationSeconds = EstimateShowcaseDurationSeconds( rideRoot, config.SpeedScale );

		try
		{
			await ToSignal( GetTree().CreateTimer( durationSeconds ), SceneTreeTimer.SignalName.Timeout );
		}
		finally
		{
			restorePlayback();
			_clockModule.GameSpeedMultiplier = 1.0f;
			if ( savedView.HasValue && parkCamera != null )
				parkCamera.RestoreViewState( savedView.Value );
		}
	}

	public bool TryGetShowcaseGameMode( out int gameMode )
	{
		switch ( CurrentLevel.ToLowerInvariant() )
		{
			case "arabian":
				gameMode = 0;
				return true;
			case "science":
				gameMode = 1;
				return true;
			case "water":
				gameMode = 2;
				return true;
			case "jungle":
				gameMode = 3;
				return true;
			default:
				gameMode = -1;
				return false;
		}
	}

	private Node3D? FindShowcaseRideBySamId( int tileId )
	{
		return FindNodeBySamId( this, tileId );
	}

	private static Node3D? FindNodeBySamId( Node root, int tileId )
	{
		foreach ( var child in root.GetChildren() )
		{
			if ( child is Node3D node3D &&
			     node3D.HasMeta( "dbg_sam_id" ) &&
			     TryGetMetadataInt( node3D, "dbg_sam_id", out int samId ) &&
			     samId == tileId )
				return node3D;

			var nested = FindNodeBySamId( child, tileId );
			if ( nested != null )
				return nested;
		}

		return null;
	}

	private Action TriggerShowcaseAnimation( Node3D rideRoot, float speedScale )
	{
		var hmpAnimator = rideRoot.GetNodeOrNull<HmpAnimator>( $"{rideRoot.Name}_hmp" );
		if ( hmpAnimator != null )
		{
			double previousSpeed = hmpAnimator.PlaybackSpeedMultiplier;
			hmpAnimator.PlaybackSpeedMultiplier = speedScale;
			hmpAnimator.TriggerOpen();
			return () =>
			{
				hmpAnimator.PlaybackSpeedMultiplier = previousSpeed;
				hmpAnimator.TriggerClose();
			};
		}

		if ( HasAnimationsUnder( rideRoot ) )
		{
			SetAnimationsPlayingUnder( rideRoot, true );
			return () => SetAnimationsPlayingUnder( rideRoot, false );
		}

		GD.Print( $"[LevelLoader] ShowcaseAnim: ride '{rideRoot.Name}' has no playable bound animation controller" );
		return static () => { };
	}

	private static double EstimateShowcaseDurationSeconds( Node3D rideRoot, float speedScale )
	{
		var hmpAnimator = rideRoot.GetNodeOrNull<HmpAnimator>( $"{rideRoot.Name}_hmp" );
		if ( hmpAnimator?.HmpData != null )
		{
			double steps = Math.Max( 1, hmpAnimator.HmpData.TransitionStepCount + hmpAnimator.HmpData.HeldStepCount );
			double stepRateMs = Math.Max( 1.0, hmpAnimator.StepRateMs );
			double speed = Math.Max( 0.01, speedScale );
			return Math.Max( 3.0, ( steps * stepRateMs ) / ( 1000.0 * speed ) + 1.5 );
		}

		return speedScale >= 1.0f ? 4.0 : 5.0;
	}

	private static bool TryGetMetadataInt( GodotObject obj, string key, out int value )
	{
		value = 0;
		if ( !obj.HasMeta( key ) )
			return false;

		var meta = obj.GetMeta( key );
		switch ( meta.VariantType )
		{
			case Variant.Type.Int:
				value = (int)(long)meta;
				return true;
			case Variant.Type.Float:
				value = (int)(double)meta;
				return true;
			default:
				return false;
		}
	}

	private readonly record struct ShowcaseAnimConfig(
		int TileId,
		float SpeedScale,
		float YawRadians,
		float Zoom,
		Vector2 PlanarOffset );
}
