using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using OpenTPW;
using OpenTWI.Files;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private async Task ShowPreviewAsync( TreeNodeVM node, int requestId )
	{
		var extension = Path.GetExtension( node.Name ).ToLowerInvariant();
		if ( extension == ".md2" )
		{
			await ShowMeshPreviewAsync( node, requestId );
			return;
		}

		byte[] data;
		WadArchive? openWad = null;
		try
		{
			if ( node.Kind == NodeKind.WadFile )
			{
				openWad = new WadArchive( node.WadDiskPath! );
				var file = TreeNodeVM.FindWadFile( openWad.Root, node.InternalPath! );
				if ( file == null )
				{
					if ( IsPreviewRequestCurrent( requestId, node ) )
						SetTextPreview( "[File not found inside WAD]" );
					return;
				}

				data = file.GetData();
			}
			else
			{
				data = File.ReadAllBytes( node.FullPath! );
			}
		}
		catch ( Exception ex )
		{
			if ( IsPreviewRequestCurrent( requestId, node ) )
				SetTextPreview( $"[Read error: {ex.Message}]" );
			return;
		}

		if ( !IsPreviewRequestCurrent( requestId, node ) )
			return;

		try
		{
			switch ( extension )
			{
				case ".fsh":
				case ".wct":
					ShowFshPreview( data, node.Name );
					break;
				case ".tga":
					ShowTgaPreview( data );
					break;
				case ".png":
				case ".jpg":
				case ".jpeg":
				case ".bmp":
					ShowRawImagePreview( data, extension, node.Name );
					break;
				case ".str":
					ShowStringFilePreview( data, node.Name );
					break;
				case ".map":
					ShowMapPreview( data, node.Name );
					break;
				case ".lnd":
					ShowLndPreview( data, node.Name );
					break;
				case ".sdt":
					ShowSdtPreview( data );
					break;
				case ".sgn":
					ShowSgnPreview( data, node.Name );
					break;
				case ".txt":
				case ".rss":
				case ".sam":
					SetTextPreview( Encoding.UTF8.GetString( data ) );
					break;
				case ".rse":
					ShowRsePreview( data, node.Name );
					break;
				case ".plb":
					ShowPlbPreview( data, node.Name );
					break;
				case ".hmp":
					ShowHmpPreview( data, node.Name );
					break;
				case ".tpws":
				case ".tpwi":
				case ".lays":
					ShowTpwsPreview( data, node.Name );
					break;
				case ".gms":
					ShowGmsPreview( data, node.Name );
					break;
				case ".dat":
					if ( data.Length >= 4 && data[0] == 'B' && data[1] == 'F' && data[2] == 'M' && data[3] == 'U' )
						ShowBfmuPreview( data );
					else if ( data.Length > 0 && !Array.Exists( data, b => b == 0 ) )
						SetTextPreview( Encoding.UTF8.GetString( data ) );
					else
						SetTextPreview( BuildHexDump( data ) );
					break;
				default:
					if ( data.Length > 0 && !Array.Exists( data, b => b == 0 ) )
						SetTextPreview( Encoding.UTF8.GetString( data ) );
					else
						SetTextPreview( BuildHexDump( data ) );
					break;
			}
		}
		finally
		{
			openWad?.Dispose();
		}

		if ( !IsPreviewRequestCurrent( requestId, node ) )
			return;

		PreviewHeader.Text = node.Name;
		StatusBar.Text = $"{node.Name}  ({data.Length:N0} bytes)";
	}
}
