using Godot;

public partial class GameUiRoot : Node
{
	private GameUiContext _context = null!;

	public void Init( GameUiContext context, ThemeParkGameUiStyle style )
	{
		_context = context;
		Name = "GameUiRoot";
		ProcessMode = ProcessModeEnum.Always;

		Node ui = style switch
		{
			ThemeParkGameUiStyle.ThemeParkWorld => new ThemeParkWorldUi(),
			_ => new ThemeParkIncUi(),
		};

		AddChild( ui );
		switch ( ui )
		{
			case ThemeParkIncUi inc:
				inc.Init( _context );
				break;
			case ThemeParkWorldUi world:
				world.Init( _context );
				break;
		}
	}
}
