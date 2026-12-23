using Godot;
using System;
using System.Collections.Generic;

internal sealed class LevelRuntimeAttachmentInstaller
{
	private readonly ILevelLoadInstallerHost _host;

	public LevelRuntimeAttachmentInstaller( ILevelLoadInstallerHost host )
	{
		_host = host;
	}

	public void Attach( InstalledLevelWad installedWad )
	{
		// Attach object interactor after meshes are spawned so it can cache them on _Ready().
		installedWad.RootNode.AddChild( new ObjectInteractor() );
		AttachControllers( installedWad );
	}

	public void AttachControllers( InstalledLevelWad installedWad )
	{
		if ( !installedWad.ControllerDriven || installedWad.AnimationsAfter <= installedWad.AnimationsBefore )
			return;

		AttachAnimationControllers( installedWad );
	}

	private void AttachAnimationControllers( InstalledLevelWad installedWad )
	{
		string companionDir = $"{installedWad.VfsBase}/{installedWad.WadName}";
		OpenTP.RseFile? rse = installedWad.HasRse
			? _host.TryLoadRseFile(
				_host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{installedWad.WadName}.RSE" ),
				installedWad.WadName )
			: null;
		OpenTP.HmpFile? hmp = installedWad.HasHmp
			? _host.TryLoadHmpFile(
				_host.ResolveCaseInsensitiveCompanionPath( companionDir, $"{installedWad.WadName}.hmp" ),
				installedWad.WadName )
			: null;

		if ( OS.IsStdOutVerbose() )
			LogAnimationControllerSetup( installedWad.WadName, rse, hmp, installedWad.AnimationsAfter - installedWad.AnimationsBefore );

		if ( hmp != null && hmp.IdleStepCount > 0 )
		{
			if ( hmp.IsNativeTerrainCacheFormat )
			{
				if ( OS.IsStdOutVerbose() )
					GD.Print( $"[LevelLoader] Native terrain-cache HMP '{installedWad.WadName}' is not an animation table; HmpAnimator skipped" );
				AttachRideVm( installedWad, rse, null );
				return;
			}

			AttachHmpAnimator( installedWad, hmp, rse );
			return;
		}

		var controller = new ObstacleController { AnimationService = _host.AnimationService };
		installedWad.RootNode.AddChild( controller );
		if ( OS.IsStdOutVerbose() )
			GD.Print( $"[LevelLoader] ObstacleController (no HMP) attached to '{installedWad.WadName}'" );
	}

	private void AttachHmpAnimator( InstalledLevelWad installedWad, OpenTP.HmpFile hmp, OpenTP.RseFile? rse )
	{
		int animationCount = Math.Max( 0, installedWad.AnimationsAfter - installedWad.AnimationsBefore );
		var metadataNodes = _host.GetCompactAnimationMetadataNodes( installedWad.AnimationsBefore, animationCount );
		var bindings = new List<(Node MetadataNode, int PartIndex)>( metadataNodes.Count );
		for ( int i = 0; i < metadataNodes.Count; i++ )
			bindings.Add( (metadataNodes[i], i) );

		if ( hmp.NumMovingParts != bindings.Count )
		{
			GD.Print( $"[LevelLoader] HMP binding mismatch for '{installedWad.WadName}': expected {hmp.NumMovingParts} moving part(s), bound {bindings.Count}" );
		}
		else
		{
			if ( OS.IsStdOutVerbose() )
				GD.Print( $"[LevelLoader] HMP binding coverage for '{installedWad.WadName}': bound all {bindings.Count} moving part(s)" );
		}

		var hmpAnim = new HmpAnimator
		{
			Name = $"{installedWad.WadName}_hmp",
			AnimationService = _host.AnimationService,
			HmpData = hmp,
			StepRateMs = _host.AnimationTickMs,
			PlaybackSpeedMultiplier = _host.AnimationSpeedMultiplier,
			AnimationsEnabled = _host.AnimationsEnabled,
		};
		foreach ( var binding in bindings )
			hmpAnim.PartBindings.Add( binding );

		installedWad.RootNode.AddChild( hmpAnim );
		if ( OS.IsStdOutVerbose() )
			GD.Print( $"[LevelLoader] HmpAnimator '{installedWad.WadName}': {bindings.Count} binding(s)  idle={hmp.IdleStepCount} trans={hmp.TransitionStepCount} held={hmp.HeldStepCount}" );

		AttachRideVm( installedWad, rse, hmpAnim );
	}

	private void AttachRideVm( InstalledLevelWad installedWad, OpenTP.RseFile? rse, HmpAnimator? hmpAnim )
	{
		if ( rse == null )
			return;

		var vm = new GodotRideVM
		{
			Name = $"{installedWad.WadName}_rse",
			RseData = rse,
			IsObstacle = installedWad.ObjectInfo?.IsObstacle == true,
			IsCameraPath = installedWad.ObjectInfo?.IsCameraPath == true,
			HmpAnim = hmpAnim,
			AnimationHost = _host,
			CompactAnimationResourcePath = $"{installedWad.VfsBase}/{installedWad.WadName}",
			CompactAnimationNodes = _host.GetCompactAnimationMetadataNodes(
				installedWad.AnimationsBefore,
				Math.Max( 0, installedWad.AnimationsAfter - installedWad.AnimationsBefore ) ),
		};
		installedWad.RootNode.AddChild( vm );
		if ( OS.IsStdOutVerbose() )
			GD.Print( $"[LevelLoader] GodotRideVM '{installedWad.WadName}': {rse.VariableCount} vars  script='{( rse.Strings.Length > 0 ? rse.Strings[0] : "?" )}'" );
	}

	private static void LogAnimationControllerSetup( string wadName, OpenTP.RseFile? rse, OpenTP.HmpFile? hmp, int animationCount )
	{
		string variableNames = rse != null ? string.Join( ", ", rse.VariableNames ) : "?";
		string hmpInfo = hmp != null
			? $"parts={hmp.NumMovingParts} idle={hmp.IdleStepCount} trans={hmp.TransitionStepCount} held={hmp.HeldStepCount}"
			: "none";
		GD.Print( $"[LevelLoader] anim-control '{wadName}': vars=[{variableNames}]  hmp=[{hmpInfo}]  anims={animationCount}" );
	}
}
