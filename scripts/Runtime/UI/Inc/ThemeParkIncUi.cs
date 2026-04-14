using Godot;

public partial class ThemeParkIncUi : Node
{
	private GameUiContext _context = null!;
	private ParkBuildHud _buildHud = null!;
	private ThemeParkIncHudOverlay _hudOverlay = null!;
	private ParkCursorController _cursorController = null!;

	public void Init( GameUiContext context )
	{
		_context = context;
		Name = "ThemeParkIncUi";
		ProcessMode = ProcessModeEnum.Always;

		_buildHud = new ParkBuildHud();
		AddChild( _buildHud );
		_buildHud.Init( _context.Loader, _context.UiScale );

		_cursorController = new ParkCursorController();
		AddChild( _cursorController );
		_cursorController.Init( _context, _buildHud );

		_hudOverlay = new ThemeParkIncHudOverlay();
		AddChild( _hudOverlay );
		_hudOverlay.Init( _context, _buildHud, _cursorController );
	}
}
