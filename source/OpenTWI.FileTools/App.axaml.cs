using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace OpenTWI.FileTools;

public partial class App : Application
{
	public override void Initialize()
	{
		AvaloniaXamlLoader.Load( this );
	}

	public override void OnFrameworkInitializationCompleted()
	{
		if ( ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop )
		{
			var win = new MainWindow();

			double s = Program.Scale;
			if ( s != 1.0 )
			{
				win.Width     *= s;
				win.Height    *= s;
				win.MinWidth  *= s;
				win.MinHeight *= s;

				// LayoutTransformControl wraps the content and applies a transform
				// that participates in the layout pass, so children receive the
				// correct available size and mouse hit-testing stays correct.
				if ( win.Content is Control root )
				{
					win.Content = null;   // detach before re-parenting
					win.Content = new LayoutTransformControl
					{
						LayoutTransform = new ScaleTransform( s, s ),
						Child           = root,
					};
				}
			}

			desktop.MainWindow = win;
		}

		base.OnFrameworkInitializationCompleted();
	}
}
