using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using OpenTPW;
using OpenTWI.Files;

namespace OpenTWI.FileTools;

public partial class MainWindow
{
	private void ShowStringFilePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new StringFile( stream );
			var sb = new StringBuilder();
			sb.AppendLine( $"{name} ({file.Entries.Length} entries)" );
			sb.AppendLine();
			for ( int i = 0; i < file.Entries.Length; i++ )
				sb.AppendLine( $"{i,4}: {file.Entries[i]}" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[STR preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowSgnPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = SgnFile.Parse( stream );
			var sb = new StringBuilder();
			sb.AppendLine( name );
			sb.AppendLine( $"Magic: 0x{file.Header.Magic:X2}" );
			sb.AppendLine( $"Reserved: 0x{file.Header.Reserved:X8}" );
			sb.AppendLine( $"Dimensions: {file.Header.Width}x{file.Header.Height}" );
			sb.AppendLine( $"Header font: {file.Header.FontName}" );
			sb.AppendLine( $"Header font file: {file.Header.FontFilename}" );
			sb.AppendLine( $"Valid records: {file.Records.Count}" );
			sb.AppendLine();

			if ( file.Records.Count == 0 )
			{
				sb.AppendLine( "No valid records were detected." );
				SetTextPreview( sb.ToString() );
				return;
			}

			sb.AppendLine( "Records:" );
			for ( int i = 0; i < Math.Min( file.Records.Count, 8 ); i++ )
			{
				var record = file.Records[i];
				sb.AppendLine(
					$"{i,2}: width={record.Width} offset=({record.OffsetX}, {record.OffsetY}, {record.OffsetZ}) " +
					$"font={DisplayOrPlaceholder( record.FontName )} file={DisplayOrPlaceholder( record.FontFilename )} " +
					$"texture_bytes={record.TextureData.Length}" );
			}

			if ( file.Records.Count > 8 )
				sb.AppendLine( $"... {file.Records.Count - 8} more record(s)" );

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SGN preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowMapPreview( byte[] data, string name )
	{
		try
		{
			if ( data.Length >= 4 && data[0] == 0x01 && data[1] == 0x2C && data[2] == 0x61 && data[3] == 0xE9 )
			{
				ShowSoundCatBankPreview( data, name );
				return;
			}

			if ( data.Length >= 4 && data[0] == 0x00 && data[1] == 0x2C && data[2] == 0x61 && data[3] == 0xE9 )
			{
				ShowSoundCatSfxPreview( data, name );
				return;
			}

			byte[] gridBytes;
			if ( data.Length == 128 * 128 )
			{
				gridBytes = data;
			}
			else if ( data.Length >= 4 &&
			          data[0] == (byte)'T' && data[1] == (byte)'P' &&
			          data[2] == (byte)'2' && data[3] == (byte)'M' &&
			          data.Length >= 4 + (128 * 128) )
			{
				gridBytes = data.Skip( 4 ).Take( 128 * 128 ).ToArray();
			}
			else
			{
				SetTextPreview( BuildHexDump( data ) );
				return;
			}

			var bitmap = BuildMapBitmap( gridBytes, 128, 128 );
			ShowBitmapPreview( bitmap, "128x128 tile map" );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[MAP preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowSoundCatBankPreview( byte[] data, string name )
	{
		using var stream = new MemoryStream( data, writable: false );
		var file = new SoundCatBankFile( stream );
		var sb = new StringBuilder();
		sb.AppendLine( $"{name} ({file.Entries.Length} bank entries)" );
		sb.AppendLine( $"Valid checksum: {file.IsValid}" );
		sb.AppendLine();
		for ( int i = 0; i < file.Entries.Length; i++ )
			sb.AppendLine( $"{i,3}: {file.Entries[i].ArchivePath}" );
		SetTextPreview( sb.ToString() );
	}

	private void ShowSoundCatSfxPreview( byte[] data, string name )
	{
		using var stream = new MemoryStream( data, writable: false );
		var file = new SoundCatSfxFile( stream );
		var sb = new StringBuilder();
		sb.AppendLine( $"{name} ({file.Entries.Length} SFX entries)" );
		sb.AppendLine( $"Valid checksum: {file.IsValid}" );
		sb.AppendLine();
		for ( int i = 0; i < file.Entries.Length; i++ )
		{
			var entry = file.Entries[i];
			sb.AppendLine( $"{i,3}: min={entry.MinDistance:0.##} max={entry.MaxDistance:0.##} scale={entry.Scale:0.##} refs=[{string.Join( ", ", entry.SoundIndices )}]" );
		}
		SetTextPreview( sb.ToString() );
	}

	private void ShowRsePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new RseFile( stream );
			var sb = new StringBuilder();

			// ─── Header ───────────────────────────────────────────
			sb.AppendLine( $"═ {name}" );
			sb.AppendLine();

			// ─── Script Name ───────────────────────────────────────
			if ( file.Strings.Length > 0 )
				sb.AppendLine( $"Script: {file.Strings[0]}" );
			sb.AppendLine();

			// ─── Memory Layout ─────────────────────────────────────
			sb.AppendLine( "Memory Configuration:" );
			sb.AppendLine( $"  Variables:      {file.VariableCount}" );
			sb.AppendLine( $"  Stack Size:     {file.StackSize}" );
			sb.AppendLine( $"  Limbo Size:     {file.LimboSize}" );
			sb.AppendLine( $"  Bounce Size:    {file.BounceSize}" );
			sb.AppendLine( $"  Walk Size:      {file.WalkSize}" );
			sb.AppendLine();

			// ─── Code Statistics ───────────────────────────────────
			sb.AppendLine( "Code Statistics:" );
			sb.AppendLine( $"  Instruction Words: {file.Words.Length}" );
			sb.AppendLine( $"  String Table:      {file.Strings.Length} entries" );
			
			// Count instruction types
			int opcodeCount = 0, varCount = 0, strCount = 0, branchCount = 0, litCount = 0;
			foreach ( var w in file.Words )
			{
				if ( RseFile.IsOpcodeWord( w ) )
					opcodeCount++;
				else if ( RseFile.IsVariableWord( w ) )
					varCount++;
				else
				{
					int mode = RseFile.ImmediateMode( w );
					if ( mode == 1 ) strCount++;
					else if ( mode == 2 ) branchCount++;
					else litCount++;
				}
			}
			sb.AppendLine( $"  Opcodes:           {opcodeCount}" );
			sb.AppendLine( $"  Variables:         {varCount}" );
			sb.AppendLine( $"  Strings:           {strCount}" );
			sb.AppendLine( $"  Branches:          {branchCount}" );
			sb.AppendLine( $"  Literals:          {litCount}" );
			sb.AppendLine();

			// ─── Variable Names ────────────────────────────────────
			if ( file.VariableNames.Length > 0 )
			{
				sb.AppendLine( "Variables:" );
				int i = 0;
				foreach ( var variable in file.VariableNames )
				{
					sb.AppendLine( $"  [{i}] {variable}" );
					i++;
				}
				sb.AppendLine();
			}

			// ─── String Table ──────────────────────────────────────
			if ( file.Strings.Length > 0 )
			{
				sb.AppendLine( "String Table:" );
				for ( int i = 0; i < file.Strings.Length; i++ )
				{
					string escaped = file.Strings[i]
						.Replace( "\n", "\\n" )
						.Replace( "\r", "\\r" )
						.Replace( "\t", "\\t" );
					sb.AppendLine( $"  [{i}] \"{escaped}\"" );
				}
				sb.AppendLine();
			}

			// ─── Instructions ──────────────────────────────────────
			sb.AppendLine( "Instructions:" );
			int maxToShow = Math.Min( file.Words.Length, 256 );
			for ( int i = 0; i < maxToShow; i++ )
			{
				uint w = file.Words[i];
				sb.Append( $"  {i,5}: 0x{w:X8}  " );

				if ( RseFile.IsOpcodeWord( w ) )
				{
					int opcodeId = RseFile.WordValue( w );
					sb.AppendLine( $"OPCODE #{opcodeId}" );
				}
				else if ( RseFile.IsVariableWord( w ) )
				{
					int varIdx = RseFile.WordValue( w );
					string varName = varIdx >= 0 && varIdx < file.VariableNames.Length
						? file.VariableNames[varIdx]
						: $"var[{varIdx}]";
					sb.AppendLine( $"VAR {varName} (#{varIdx})" );
				}
				else
				{
					int mode = RseFile.ImmediateMode( w );
					int val = RseFile.WordValue( w );
					switch ( mode )
					{
						case 0: // literal
							int lit = RseFile.LiteralValue( w );
							sb.AppendLine( $"LITERAL {lit}" );
							break;
						case 1: // string ref
							string str = val >= 0 && val < file.Strings.Length
								? $"\"{file.Strings[val]}\""
								: $"[#{val}]";
							sb.AppendLine( $"STRING {str}" );
							break;
						case 2: // branch addr
							sb.AppendLine( $"BRANCH @{val}" );
							break;
						default:
							sb.AppendLine( $"UNKNOWN mode={mode} val={val}" );
							break;
					}
				}
			}

			if ( file.Words.Length > maxToShow )
				sb.AppendLine( $"  ... ({file.Words.Length - maxToShow} more instructions)" );

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[RSE preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowHmpPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new HmpFile( stream );
			var sb = new StringBuilder();
			sb.AppendLine( name );
			sb.AppendLine( $"Objects: {file.NumObjects}" );
			sb.AppendLine( $"Moving parts: {file.NumMovingParts}" );
			sb.AppendLine( $"Total frames: {file.TotalFrames}" );
			sb.AppendLine( $"Idle steps: {file.IdleStepCount}" );
			sb.AppendLine( $"Transition steps: {file.TransitionStepCount}" );
			sb.AppendLine( $"Held steps: {file.HeldStepCount}" );
			sb.AppendLine( $"Bounds min: {file.BoundsMin}" );
			sb.AppendLine( $"Bounds max: {file.BoundsMax}" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[HMP preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowTpwsPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new TpwsSaveFile( stream );

			var root = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 10,
			};

			var summary = new Grid { ColumnDefinitions = new ColumnDefinitions( "220,*" ) };
			int row = 0;
			AddInfoRow( summary, ref row, "File type", $"0x{file.FileType:X8}" );
			AddInfoRow( summary, ref row, "Version", file.FileVersion.ToString() );
			AddInfoRow( summary, ref row, "Online save", file.IsOnlineSave.ToString() );
			AddInfoRow( summary, ref row, "Path tiles", file.PathTiles.Count.ToString() );
			AddInfoRow( summary, ref row, "Object pool offset", file.ObjectPoolOffset.ToString( "X" ) );
			AddInfoRow( summary, ref row, "Total object count", file.TotalObjectCount.ToString() );
			AddInfoRow( summary, ref row, "Secondary object count", file.SecondaryObjectCount.ToString() );
			root.Children.Add( summary );

			root.Children.Add( new TextBlock
			{
				Text = "Editable candidate fields",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );

			var editor = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions( "220,180,Auto" ),
				RowDefinitions = new RowDefinitions( "Auto,Auto,Auto" ),
			};
			var operationBox = AddEditableIntRow( editor, 0, "Current operation", file.GameState.CurrentOperationCandidate );
			var shareBox = AddEditableIntRow( editor, 1, "Share percentage", file.GameState.SharePercentageCandidate );
			var scenarioBox = AddEditableIntRow( editor, 2, "Scenario phase", file.GameState.ScenarioPhaseCandidate );
			root.Children.Add( editor );

			var saveButton = new Button
			{
				Content = "Save Copy…",
				HorizontalAlignment = HorizontalAlignment.Left,
			};
			saveButton.Click += async (_, __) =>
			{
				try
				{
					if ( TryParseOptionalInt( operationBox.Text, out var operation ) )
						file.SetCurrentOperationCandidate( operation ?? 0 );
					if ( TryParseOptionalInt( shareBox.Text, out var share ) )
						file.SetSharePercentageCandidate( share ?? 0 );
					if ( TryParseOptionalInt( scenarioBox.Text, out var scenario ) )
						file.SetScenarioPhaseCandidate( scenario ?? 0 );

					var storageFile = await StorageProvider.SaveFilePickerAsync( new FilePickerSaveOptions
					{
						Title = "Save TPWS copy",
						SuggestedFileName = name,
					} );
					var outputPath = storageFile?.TryGetLocalPath();
					if ( string.IsNullOrEmpty( outputPath ) )
						return;

					file.Save( outputPath );
					SetStatus( $"Saved copy to {outputPath}" );
				}
				catch ( Exception ex )
				{
					SetStatus( $"Save failed: {ex.Message}" );
				}
			};
			root.Children.Add( saveButton );

			if ( file.PathTiles.Count > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Path tile preview",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );
				root.Children.Add( new Image
				{
					Source = BuildPathTileBitmap( file.PathTiles ),
					Width = 256,
					Height = 256,
					Stretch = Stretch.Uniform,
					HorizontalAlignment = HorizontalAlignment.Left,
				} );
			}

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[TPWS preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private TextBox AddEditableIntRow( Grid grid, int row, string label, int? value )
	{
		var labelBlock = new TextBlock
		{
			Text = label,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = Brushes.Gainsboro,
		};
		Grid.SetRow( labelBlock, row );
		grid.Children.Add( labelBlock );

		var box = new TextBox { Text = value?.ToString() ?? string.Empty };
		Grid.SetRow( box, row );
		Grid.SetColumn( box, 1 );
		grid.Children.Add( box );
		return box;
	}

	private void ShowGmsPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new GmsFile( stream );

			var root = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 10,
			};

			var summary = new Grid { ColumnDefinitions = new ColumnDefinitions( "220,*" ) };
			int row = 0;
			AddInfoRow( summary, ref row, "Name", name );
			AddInfoRow( summary, ref row, "File type", "GMS save/meta container" );
			AddInfoRow( summary, ref row, "Size", $"{file.RawData.Length:N0} bytes" );
			AddInfoRow( summary, ref row, "First marker offset", file.FirstMarkerOffset >= 0 ? $"0x{file.FirstMarkerOffset:X}" : "(none)" );
			AddInfoRow( summary, ref row, "Header records", file.HeaderRecords.Count.ToString() );
			AddInfoRow( summary, ref row, "Known markers", file.Markers.Count.ToString() );
			AddInfoRow( summary, ref row, "ASCII strings", file.AsciiStrings.Count.ToString() );
			root.Children.Add( summary );

			if ( file.Markers.Count > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Known markers",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var markerText = string.Join(
					Environment.NewLine,
					file.Markers.Select( marker => $"0x{marker.Offset:X4}  {marker.Name}" ) );
				root.Children.Add( CreateMonospaceBlock( markerText ) );
			}

			var displayStrings = file.AsciiStrings
				.Where( entry => entry.Text.All( ch => char.IsLetterOrDigit( ch ) || ch == '_' || ch == '-' ) )
				.Take( 24 )
				.ToArray();
			if ( displayStrings.Length > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "ASCII strings",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var stringText = string.Join(
					Environment.NewLine,
					displayStrings.Select( entry => $"0x{entry.Offset:X4}  {entry.Text}" ) );
				root.Children.Add( CreateMonospaceBlock( stringText ) );
			}

			var interestingRecords = file.HeaderRecords
				.Where( record => !record.IsAllZero )
				.Take( 24 )
				.ToArray();
			if ( interestingRecords.Length > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Header record preview",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
					FontSize = 14,
				} );

				var recordSb = new StringBuilder();
				recordSb.AppendLine( "offset    u32[0]      u32[1]      u32[2]      u32[3]" );
				foreach ( var record in interestingRecords )
				{
					recordSb.AppendLine(
						$"0x{record.Offset:X4}  0x{record.Value0:X8}  0x{record.Value1:X8}  0x{record.Value2:X8}  0x{record.Value3:X8}" );
				}

				root.Children.Add( CreateMonospaceBlock( recordSb.ToString() ) );
			}

			root.Children.Add( new TextBlock
			{
				Text = "Hex preview",
				FontFamily = "Monospace",
				Foreground = Brushes.Gainsboro,
				FontSize = 14,
			} );
			root.Children.Add( CreateMonospaceBlock( BuildHexDump( data ) ) );

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[GMS preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static TextBox CreateMonospaceBlock( string text )
	{
		return new TextBox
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

	private void ShowSdtPreview( byte[] data )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var archive = new SdtArchive( stream );

			var root = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 10,
			};

			var exportAll = new Button
			{
				Content = "Export all tracks…",
				HorizontalAlignment = HorizontalAlignment.Left,
			};
			exportAll.Click += async (_, __) => await SdtExportAllTracks( archive );
			root.Children.Add( exportAll );

			var table = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions( "3*,Auto,Auto,Auto,Auto" ),
				RowDefinitions = new RowDefinitions( "Auto" ),
			};

			AddSdtHeaderCell( table, 0, "Track" );
			AddSdtHeaderCell( table, 1, "Type" );
			AddSdtHeaderCell( table, 2, "Bytes" );
			AddSdtHeaderCell( table, 3, string.Empty );
			AddSdtHeaderCell( table, 4, string.Empty );

			int row = 1;
			Regex Digits = new(@"\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
			string PadNumbers(string s) => s == null ? "" : Digits.Replace(s, m => m.Value.PadLeft(10, '0')); 

			foreach (var track in archive.soundFiles
				.OrderBy(t => PadNumbers(t.Name), StringComparer.OrdinalIgnoreCase)
				.ThenBy(t => t.Name ?? "", StringComparer.OrdinalIgnoreCase)) // tie-breaker
			{
				table.RowDefinitions.Add( new RowDefinition( GridLength.Auto ) );
				AddSdtBodyCell( table, row, 0, track.Name );
				AddSdtBodyCell( table, row, 1, track.SoundType.ToString() );
				AddSdtBodyCell( table, row, 2, $"{track.SoundData.Length:N0}" );

				var playButton = new Button
				{
					Content = "Play",
					Margin = new Thickness( 0, 2, 6, 2 ),
				};
				playButton.Click += async (_, __) => await SdtPlayTrack( track );
				Grid.SetRow( playButton, row );
				Grid.SetColumn( playButton, 3 );
				table.Children.Add( playButton );

				var exportButton = new Button
				{
					Content = "Export…",
					Margin = new Thickness( 0, 2, 0, 2 ),
				};
				exportButton.Click += async (_, __) => await SdtExportTrack( track );
				Grid.SetRow( exportButton, row );
				Grid.SetColumn( exportButton, 4 );
				table.Children.Add( exportButton );

				row++;
			}

			root.Children.Add( table );

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SDT preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static void AddSdtHeaderCell( Grid table, int column, string text )
	{
		var cell = new TextBlock
		{
			Text = text,
			FontFamily = "Monospace",
			FontWeight = FontWeight.Bold,
			Foreground = Brushes.Gainsboro,
			Margin = new Thickness( 0, 0, 12, 6 ),
		};
		Grid.SetRow( cell, 0 );
		Grid.SetColumn( cell, column );
		table.Children.Add( cell );
	}

	private static void AddSdtBodyCell( Grid table, int row, int column, string text )
	{
		var cell = new TextBlock
		{
			Text = text,
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = Brushes.LightGray,
			Margin = new Thickness( 0, 2, 12, 2 ),
		};
		Grid.SetRow( cell, row );
		Grid.SetColumn( cell, column );
		table.Children.Add( cell );
	}

	private void ShowBfmuPreview( byte[] data )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var reader = new BFMUReader( stream );
			var chars = reader.CharacterArray();
			var sb = new StringBuilder();
			sb.AppendLine( $"Character count: {chars.Count}" );
			sb.AppendLine();
			for ( int i = 0; i < chars.Count; i++ )
				sb.AppendLine( $"{i + 1,4}: U+{(int)chars[i]:X4} '{chars[i]}'" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[BFMU preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}
}
