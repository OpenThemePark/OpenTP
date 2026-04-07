using System;
using System.IO;
using System.Linq;
using System.Text;
using OpenTPW;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private void ShowPlbPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new PlbFile( stream );
			var sb = new StringBuilder();

			sb.AppendLine( name );
			sb.AppendLine( $"Primary entries: {file.EntryCount}" );
			sb.AppendLine( $"Primary record size: {file.RecordSize} bytes" );
			sb.AppendLine( $"Primary layout: control={PlbFile.PrimaryPaletteOffset} bytes, palette={PlbFile.PrimaryPaletteSize} bytes, name={PlbFile.PrimaryNameSize} bytes" );
			sb.AppendLine( $"Auxiliary entries: {file.AuxiliaryEntryCount}" );
			sb.AppendLine( $"Auxiliary record size: {file.AuxiliaryRecordSize} bytes" );
			sb.AppendLine( $"Footer bytes: {file.FooterData.Length}" );
			sb.AppendLine( $"Matches Tp2 layout: {file.LooksLikeTp2Layout()}" );
			sb.AppendLine();

			sb.AppendLine( "Primary particle entries:" );
			foreach ( var entry in file.Entries )
			{
				var firstColor = entry.Palette.FirstOrDefault();
				var lastColor = entry.Palette.LastOrDefault();
				sb.AppendLine(
					$"  [{entry.Index,3}] {DisplayOrPlaceholder( entry.Name ),-20} " +
					$"controls_nz={entry.NonZeroControlWordCount,2} " +
					$"flag=0x{entry.GetWord( 4 ):X8} " +
					$"palette={firstColor.Hex}->{lastColor.Hex}" );
			}

			if ( file.AuxiliaryEntries.Count > 0 )
			{
				sb.AppendLine();
				sb.AppendLine( "Auxiliary effect entries:" );
				foreach ( var entry in file.AuxiliaryEntries )
				{
					string controlSummary = string.Join(
						", ",
						entry.ControlWords
							.Select( ( value, index ) => ( value, index ) )
							.Where( pair => pair.value != 0 )
							.Take( 5 )
							.Select( pair => $"w{pair.index:D2}=0x{pair.value:X8}" ) );

					if ( string.IsNullOrEmpty( controlSummary ) )
						controlSummary = "(all zero)";

					sb.AppendLine( $"  [{entry.Index,3}] {DisplayOrPlaceholder( entry.Name ),-12} {controlSummary}" );
				}
			}

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[PLB preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}
}
