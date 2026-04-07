using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using OpenTPW;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private const int HexDumpPreviewLength = 512;

	private void SetTextPreview( string text )
	{
		PreviewArea.Content = new TextBox
		{
			Text = text,
			IsReadOnly = true,
			FontFamily = "Monospace",
			TextWrapping = TextWrapping.NoWrap,
			AcceptsReturn = true,
			AcceptsTab = true,
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#101010" ) ),
			Foreground = Brushes.Gainsboro,
			BorderThickness = new Thickness( 0 ),
			Padding = new Thickness( 12 ),
		};
	}

	private string BuildHexDump( byte[] data )
	{
		var sb = new StringBuilder();
		int length = Math.Min( data.Length, HexDumpPreviewLength );
		for ( int offset = 0; offset < length; offset += 16 )
		{
			int lineLength = Math.Min( 16, length - offset );
			sb.Append( $"{offset:X4}: " );
			for ( int i = 0; i < 16; i++ )
				sb.Append( i < lineLength ? $"{data[offset + i]:X2} " : "   " );

			sb.Append( " " );
			for ( int i = 0; i < lineLength; i++ )
			{
				byte b = data[offset + i];
				sb.Append( b is >= 32 and < 127 ? (char)b : '.' );
			}

			sb.AppendLine();
		}

		if ( data.Length > length )
			sb.AppendLine( $"... truncated ({data.Length:N0} bytes total)" );

		return sb.ToString();
	}

	private void AddInfoRow( Grid grid, ref int row, string label, string value )
	{
		grid.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
		var labelBlock = new TextBlock
		{
			Text = label,
			Foreground = Brushes.Gray,
			Margin = new Thickness( 0, 0, 10, 4 ),
		};
		Grid.SetRow( labelBlock, row );
		grid.Children.Add( labelBlock );

		var valueBlock = new TextBlock
		{
			Text = value,
			Foreground = Brushes.Gainsboro,
			TextWrapping = TextWrapping.Wrap,
		};
		Grid.SetRow( valueBlock, row );
		Grid.SetColumn( valueBlock, 1 );
		grid.Children.Add( valueBlock );
		row++;
	}

	private bool TryParseOptionalInt( string? text, out int? value )
	{
		value = null;
		if ( string.IsNullOrWhiteSpace( text ) )
			return true;
		if ( int.TryParse( text.Trim(), out var parsed ) )
		{
			value = parsed;
			return true;
		}

		return false;
	}

	private static string DisplayOrPlaceholder( string? value )
	{
		return string.IsNullOrWhiteSpace( value ) ? "(empty)" : value.Trim();
	}

	private async Task ExportToPng( Bitmap bitmap, string? suggestedName )
	{
		var storageFile = await StorageProvider.SaveFilePickerAsync( new FilePickerSaveOptions
		{
			Title = "Export PNG",
			SuggestedFileName = Path.GetFileNameWithoutExtension( suggestedName ?? "image" ) + ".png",
		} );
		var outputPath = storageFile?.TryGetLocalPath();
		if ( string.IsNullOrEmpty( outputPath ) )
			return;

		await using var fileStream = File.Create( outputPath );
		bitmap.Save( fileStream );
		SetStatus( $"Exported PNG to {outputPath}" );
	}

	private async Task SdtPlayTrack( MP2File track )
	{
		var ext = track.SoundType is MP2File.SoundTypes.WAV or MP2File.SoundTypes.WAV_OLD ? ".wav" : ".mp2";
		var tempPath = Path.Combine( Path.GetTempPath(), $"{Path.GetFileNameWithoutExtension( track.Name )}_{Guid.NewGuid():N}{ext}" );
		await File.WriteAllBytesAsync( tempPath, track.SoundData );
		Process.Start( new ProcessStartInfo
		{
			FileName = tempPath,
			UseShellExecute = true,
		} );
	}

	private async Task SdtExportTrack( MP2File track )
	{
		var ext = track.SoundType is MP2File.SoundTypes.WAV or MP2File.SoundTypes.WAV_OLD ? ".wav" : ".mp2";
		var storageFile = await StorageProvider.SaveFilePickerAsync( new FilePickerSaveOptions
		{
			Title = "Export audio track",
			SuggestedFileName = Path.GetFileNameWithoutExtension( track.Name ) + ext,
		} );
		var outputPath = storageFile?.TryGetLocalPath();
		if ( string.IsNullOrEmpty( outputPath ) )
			return;

		await File.WriteAllBytesAsync( outputPath, track.SoundData );
		SetStatus( $"Exported track to {outputPath}" );
	}

	private async Task SdtExportAllTracks( SdtArchive archive )
	{
		var folders = await StorageProvider.OpenFolderPickerAsync( new FolderPickerOpenOptions
		{
			Title = "Select export folder",
			AllowMultiple = false,
		} );
		var folderPath = folders.FirstOrDefault()?.TryGetLocalPath();
		if ( string.IsNullOrEmpty( folderPath ) )
			return;

		foreach ( var track in archive.soundFiles )
		{
			var ext = track.SoundType is MP2File.SoundTypes.WAV or MP2File.SoundTypes.WAV_OLD ? ".wav" : ".mp2";
			var fileName = Path.GetFileNameWithoutExtension( track.Name ) + ext;
			await File.WriteAllBytesAsync( Path.Combine( folderPath, fileName ), track.SoundData );
		}

		SetStatus( $"Exported {archive.soundFiles.Count} track(s) to {folderPath}" );
	}
}
