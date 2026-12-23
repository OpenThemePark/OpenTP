using Godot;
using System.Linq;

public enum ParkOutcome
{
	Bankrupt,
	Dismissed,
	Won,
}

// The end of a park, after the original: 00649E60 (lost) and 0064A0B0 (won). Bankruptcy
// comes from the account's month close; dismissal and winning are not triggered yet. See
// docs/decompile/park-end.md.
public partial class LevelLoader
{
	private const string EndWad = "end";
	private GameEndScreen? _gameEnd;
	private Node3D? _celebration;

	public bool GameEnded => _gameEnd != null && GodotObject.IsInstanceValid( _gameEnd );

	public bool EndPark( ParkOutcome outcome )
	{
		if ( GameEnded || _fs == null || CurrentLevel is "lobby" or "menu" )
			return false;
		if ( outcome == ParkOutcome.Won )
			_celebration = StartCelebration();
		else
		{
			// Every attraction breaks down and Gates.RSE plays its closing-down clips.
			foreach ( var attraction in PlacedAttractions().ToList() )
				SetRideStatus( attraction, RideStatus.BrokenDown );
			EntranceGate?.SetVar( "VAR_COMMAND", 2 );
		}

		var camera = GetViewport().GetCamera3D() as ParkCamera;
		FrameEnding( camera );

		var text = UiText.Get( outcome switch
		{
			ParkOutcome.Bankrupt => UiString.SystemBankrupt,
			ParkOutcome.Dismissed => UiString.SystemFired,
			_ => UiString.SystemCongrats,
		} ).Replace( '\n', ' ' );
		_gameEnd = new GameEndScreen( text, () =>
		{
			// The celebration leaves with its screen; a lost park stays as it is.
			_celebration?.QueueFree();
			_celebration = null;
			_gameEnd = null;
		} );
		// Also when the level is left while the panel is up.
		_gameEnd.TreeExiting += () =>
		{
			if ( GodotObject.IsInstanceValid( camera ) )
				camera!.ReleaseView();
		};
		AddChild( _gameEnd );
		return true;
	}

	// The camera takes a place on the approach, outside the park, and looks at the gates;
	// for a won park it backs off and looks over them, where the celebration plays.
	// END.SAM asks for a constrained camera; the native viewpoint is not known.
	private void FrameEnding( ParkCamera? camera )
	{
		if ( camera == null || EntranceGate?.GetParent() is not Node3D gate )
			return;
		// The gate model carries its own world position.
		Aabb? bounds = null;
		foreach ( var mesh in gate.FindChildren( "*", "MeshInstance3D", true, false ).OfType<MeshInstance3D>() )
		{
			var box = mesh.GlobalTransform * mesh.GetAabb();
			bounds = bounds?.Merge( box ) ?? box;
		}
		if ( bounds is not { } gates )
			return;
		var centre = gates.GetCenter();
		if ( _celebration != null )
			camera.HoldView( centre + new Vector3( 0, 30, 170 ), centre + new Vector3( 0, 45, -60 ) );
		else
			camera.HoldView( centre + new Vector3( 0, 25, 85 ), centre );
	}

	// The park's own features/end.wad: its script, and the child script with the fireworks.
	private Node3D? StartCelebration()
	{
		var path = $"levels/{CurrentLevel}/features/{EndWad}.wad";
		if ( !System.IO.File.Exists( _fs.GetAbsolutePath( path ) ) || _terrainTextureCache == null )
		{
			GD.PushWarning( $"[LevelLoader] No {path}" );
			return null;
		}
		var parent = AddNamedChild( "celebration" );
		var installed = _categoryInstaller.InstallOne( new LevelCategoryInstallRequest(
			VfsBase: $"levels/{CurrentLevel}/features",
			TerrainTextures: _terrainTextureCache,
			Parent: parent,
			Label: "feature" ), _fs.GetAbsolutePath( path ) );
		var show = installed?.RootNode.GetNodeOrNull<GodotRideVM>( $"{installed.WadName}_rse" );
		if ( installed == null || show == null )
			return parent;
		// SPAWNCHILD is not run by the script machine: start AnimCtrl.RSE beside its parent.
		var wadPath = installed.WadVfsPath;
		if ( TryLoadRseFile( ResolveCaseInsensitiveCompanionPath( wadPath, "AnimCtrl.RSE" ), EndWad ) is { } control )
			installed.RootNode.AddChild( new GodotRideVM
			{
				Name = "end_control",
				RseData = control,
				AnimationHost = this,
				CompactAnimationResourcePath = show.CompactAnimationResourcePath,
				CompactAnimationNodes = show.CompactAnimationNodes,
			} );
		return parent;
	}
}
