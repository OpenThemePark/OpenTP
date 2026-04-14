using Godot;

public partial class ThemeParkWorldUi : Node
{
	private GameUiContext _context = null!;

	public void Init( GameUiContext context )
	{
		_context = context;
		Name = "ThemeParkWorldUi";
		GD.Print( "[GameUi] Theme Park World UI entrypoint loaded; using placeholder for now." );
	}
}
