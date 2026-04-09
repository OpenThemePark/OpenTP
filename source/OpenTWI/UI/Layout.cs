using OpenTWI.UI;

namespace OpenTWI;

internal class Layout
{
	public RootPanel Hud { get; } = RootPanel.Instance ?? new RootPanel();

	public virtual void OnInit()
	{

	}
}
