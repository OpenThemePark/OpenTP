using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace OpenTWI.FileTools;

public partial class MainWindow : Window
{
	public MainWindow()
	{
		InitializeComponent();
		TreeNodeVM.StatusUpdate = SetStatus;
		SetupContextMenus();

		var solutionDir = Path.GetFullPath( Path.Combine(
			AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		var defaultData = Path.Combine( solutionDir, "OGData", "Data" );
		if ( !Directory.Exists( defaultData ) )
			defaultData = string.Empty;

		DataPathBox.Text = defaultData;
		if ( !string.IsNullOrEmpty( defaultData ) )
			RefreshTree( defaultData );
	}

	private async void OnBrowseClicked( object? sender, RoutedEventArgs e )
	{
		var folders = await StorageProvider.OpenFolderPickerAsync( new FolderPickerOpenOptions
		{
			Title = "Select game Data/ folder",
			AllowMultiple = false,
		} );
		if ( folders.Count == 0 )
			return;

		var path = folders[0].TryGetLocalPath();
		if ( path == null )
			return;

		DataPathBox.Text = path;
		RefreshTree( path );
	}
}
