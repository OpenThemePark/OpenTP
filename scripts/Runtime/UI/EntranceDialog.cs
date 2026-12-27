using Godot;
using System.Linq;

/// <summary>
/// "Edit entrance" on the gate: the Park Gates window, on a layer of its own that goes away with
/// it.
/// </summary>
public static class EntranceDialog
{
	public static void Open( Node host, ParkFinance finance )
	{
		// The gate object does not carry the loader.
		if ( host.GetTree().Root.FindChildren( "*", "Node", true, false ).OfType<LevelLoader>()
				.FirstOrDefault( level => level.Finance == finance ) is not { } level )
			return;
		var layer = new CanvasLayer { Layer = 30, ProcessMode = Node.ProcessModeEnum.Always };
		var dialog = new IncParkInfoDialog { Name = "Entrance" };
		layer.AddChild( dialog );
		host.AddChild( layer );
		dialog.Init( level );
		SecondScreen.DockDialog( layer, dialog );
		// Opened once it has moved: leaving its parent takes a window off the stack.
		Callable.From( () =>
		{
			dialog.Open( gates: true );
			dialog.VisibilityChanged += () =>
			{
				if ( dialog.Visible )
					return;
				UiWindowStack.Remove( dialog.Close );
				layer.QueueFree();
			};
		} ).CallDeferred();
	}
}
