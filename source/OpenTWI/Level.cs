namespace OpenTWI;

/// <summary>
/// Stub level class — wires Update/Render into the renderer loop
/// and owns the HUD panel tree.
/// </summary>
public class Level
{
	public static Level? Current { get; private set; }

	public UI.RootPanel Hud { get; } = new();

	public string Name { get; }

	public Level( string name )
	{
		Name    = name;
		Current = this;
	}

	public void Update() => Hud.Update();
	public void Render() => Hud.Draw();
}
