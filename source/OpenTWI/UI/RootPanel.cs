using Veldrid;

namespace OpenTWI.UI;

public class RootPanel : Panel
{
	public List<Panel> Children { get; set; } = new();
	public static RootPanel? Instance { get; set; }

	public RootPanel()
	{
		Instance ??= this;
	}

	protected override void OnRender()
	{
		Children.ForEach( child => child.Draw() );
	}

	protected override void OnUpdate()
	{
		Children.ForEach( child => child.Update() );
	}

	public T AddChild<T>( T? obj = null ) where T : Panel
	{
		if ( obj is null )
			obj = Activator.CreateInstance( typeof( T ) ) as T
				?? throw new InvalidOperationException( $"Could not create UI panel of type {typeof( T ).FullName}." );

		Children.Add( obj );

		return obj;
	}
}
