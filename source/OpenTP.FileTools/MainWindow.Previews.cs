using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using OpenTP.Files;

namespace OpenTP.FileTools;

public class SdtTrackViewModel
{
	public required string Name { get; init; }
	public string? Speaker { get; init; }
	public string? Description { get; init; }
	public string? Category { get; init; }
	public required string Type { get; init; }
	public required string Bytes { get; init; }
	public required MP2File SoundFile { get; init; }
}

public class StrEntryViewModel
{
	public int Index { get; init; }
	public required string Text { get; init; }
}

public class SamFlatEntry
{
	public string Key { get; set; } = "";
	public string Value { get; set; } = "";
}

public class SamTreeNode
{
	public required string Label { get; init; }
	public string Value { get; set; } = "";
	public bool IsLeaf { get; set; }
	public List<SamTreeNode> Children { get; } = new();
}

public partial class MainWindow
{
	private static readonly Lazy<IReadOnlyDictionary<byte, char>> LocaleMultibyteTable = new( BuildLocaleMultibyteTable );

	private void ShowSamPreview( byte[] data, string name )
	{
		try
		{
			var text = Encoding.UTF8.GetString( data );
			var treeNodes = ParseSamTree( text );
			var rawText = CreateMonospaceBlock( text );

			var rootNode = new Grid
			{
				RowDefinitions = new RowDefinitions( "Auto,*" ),
				Margin = new Thickness( 12 ),
			};

			var header = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions( "*,Auto,Auto" ),
				Margin = new Thickness( 0, 0, 0, 10 ),
			};

			var label = new TextBlock
			{
				Text = name,
				FontWeight = FontWeight.Bold,
				VerticalAlignment = VerticalAlignment.Center,
			};
			header.Children.Add( label );

			var treeButton = new Button
			{
				Content = "Tree",
				Margin = new Thickness( 8, 0, 6, 0 ),
				MinWidth = 64,
			};
			Grid.SetColumn( treeButton, 1 );
			header.Children.Add( treeButton );

			var textButton = new Button
			{
				Content = "Text",
				MinWidth = 64,
			};
			Grid.SetColumn( textButton, 2 );
			header.Children.Add( textButton );

			Grid.SetRow( header, 0 );
			rootNode.Children.Add( header );

			var contentHost = new ContentControl
			{
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				VerticalContentAlignment = VerticalAlignment.Stretch,
			};
			Grid.SetRow( contentHost, 1 );
			rootNode.Children.Add( contentHost );

			Control BuildTreeView()
			{
				var headerRow = new Grid
				{
					ColumnDefinitions = new ColumnDefinitions( "2*,3*" ),
					Margin = new Thickness( 0, 0, 0, 6 ),
				};
				headerRow.Children.Add( new TextBlock
				{
					Text = "Key",
					FontFamily = "Monospace",
					FontWeight = FontWeight.SemiBold,
					Foreground = Brushes.LightGray,
				} );
				var valueHeader = new TextBlock
				{
					Text = "Value",
					FontFamily = "Monospace",
					FontWeight = FontWeight.SemiBold,
					Foreground = Brushes.LightGray,
				};
				Grid.SetColumn( valueHeader, 1 );
				headerRow.Children.Add( valueHeader );

				var tree = new TreeView
				{
					ItemsSource = treeNodes.Select( BuildSamTreeItem ).ToArray(),
				};

				var layout = new Grid
				{
					RowDefinitions = new RowDefinitions( "Auto,*" ),
				};
				layout.Children.Add( headerRow );
				var treeScroll = new ScrollViewer
				{
					Content = tree,
					HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
					VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				};
				Grid.SetRow( treeScroll, 1 );
				layout.Children.Add( treeScroll );
				return layout;
			}

			void SetMode( bool treeMode )
			{
				contentHost.Content = treeMode ? BuildTreeView() : rawText;
				treeButton.IsEnabled = !treeMode;
				textButton.IsEnabled = treeMode;
			}

			treeButton.Click += (_, __) => SetMode( true );
			textButton.Click += (_, __) => SetMode( false );
			SetMode( true );

			PreviewArea.Content = rootNode;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SAM preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static readonly Regex SamKeyValueSplitter = new( "\\s+", RegexOptions.Compiled );

	private List<SamFlatEntry> ParseSamFlat( string text )
	{
		var lines = text.Replace( "\r\n", "\n" ).Split( '\n' ).Select( l => l.TrimEnd() ).ToArray();
		var entries = new List<SamFlatEntry>();

		for ( int i = 0; i < lines.Length; i++ )
		{
			var line = lines[i].Trim();

			if ( string.IsNullOrEmpty( line ) || line.StartsWith( '#' ) )
				continue;

			if ( line == "---" )
			{
				// Skip block contents for now
				while ( i < lines.Length && lines[i].Trim() != "---" )
					i++;
				continue;
			}

			var parts = SamKeyValueSplitter.Split( line, 2 );
			if ( parts.Length >= 1 )
			{
				var key = parts[0].Trim();
				var value = parts.Length > 1 ? parts[1].Trim() : "";
				if ( key.Length > 0 )
				{
					var keyParts = key.Split( '.' );
					var indent = new string( ' ', Math.Max( 0, keyParts.Length - 1 ) * 2 );
					var indentedKey = indent + keyParts.Last();
					entries.Add( new SamFlatEntry { Key = indentedKey, Value = value } );
				}
			}
		}

		return entries;
	}

	private List<SamTreeNode> ParseSamTree( string text )
	{
		var root = new List<SamTreeNode>();
		var index = new Dictionary<string, SamTreeNode>( StringComparer.OrdinalIgnoreCase );
		var lines = text.Replace( "\r\n", "\n" ).Split( '\n' ).Select( l => l.TrimEnd() ).ToArray();

		for ( int i = 0; i < lines.Length; i++ )
		{
			var line = lines[i].Trim();
			if ( string.IsNullOrEmpty( line ) || line.StartsWith( '#' ) )
				continue;

			if ( line == "---" )
			{
				while ( i + 1 < lines.Length && lines[i + 1].Trim() != "---" )
					i++;
				continue;
			}

			var parts = SamKeyValueSplitter.Split( line, 2 );
			var key = parts[0].Trim();
			var value = parts.Length > 1 ? parts[1].Trim() : "";
			if ( key.Length == 0 )
				continue;

			var keyParts = key.Split( '.', StringSplitOptions.RemoveEmptyEntries );
			if ( keyParts.Length == 0 )
				continue;

			string currentPath = "";
			List<SamTreeNode> currentChildren = root;
			SamTreeNode? currentNode = null;

			for ( int partIndex = 0; partIndex < keyParts.Length; partIndex++ )
			{
				string segment = keyParts[partIndex];
				currentPath = currentPath.Length == 0 ? segment : $"{currentPath}.{segment}";
				if ( !index.TryGetValue( currentPath, out var node ) )
				{
					node = new SamTreeNode
					{
						Label = segment,
					};
					index[currentPath] = node;
					currentChildren.Add( node );
				}

				currentNode = node;
				currentChildren = node.Children;
			}

			if ( currentNode != null )
			{
				currentNode.Value = value;
				currentNode.IsLeaf = true;
			}
		}

		return root;
	}

	private TreeViewItem BuildSamTreeItem( SamTreeNode node )
	{
		var header = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions( "2*,3*" ),
		};
		header.Children.Add( new TextBlock
		{
			Text = node.Label,
			FontFamily = "Monospace",
			Foreground = node.IsLeaf ? Brushes.Gainsboro : Brushes.LightSkyBlue,
		} );
		var valueBlock = new TextBlock
		{
			Text = node.Value,
			FontFamily = "Monospace",
			Foreground = Brushes.Gainsboro,
			TextWrapping = TextWrapping.Wrap,
		};
		Grid.SetColumn( valueBlock, 1 );
		header.Children.Add( valueBlock );

		var item = new TreeViewItem
		{
			Header = header,
			IsExpanded = true,
		};

		if ( node.Children.Count > 0 )
			item.ItemsSource = node.Children.Select( BuildSamTreeItem ).ToArray();

		return item;
	}

	private void ShowStringFilePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new StringFile( stream );

			var root = new Grid
			{
				RowDefinitions = new RowDefinitions("Auto, *"),
				Margin = new Thickness( 12 ),
			};

			var label = new TextBlock
			{
				Text = $"{name} ({file.Entries.Length} entries)",
				FontWeight = FontWeight.Bold,
			};
			Grid.SetRow( label, 0 );
			root.Children.Add( label );

			var dataGrid = new DataGrid
			{
				AutoGenerateColumns = false,
				IsReadOnly = true,
				GridLinesVisibility = DataGridGridLinesVisibility.All,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Stretch,
				MinHeight = 180,
			};

			var entries = new List<StrEntryViewModel>();
			for ( int i = 0; i < file.Entries.Length; i++ )
			{
				entries.Add( new StrEntryViewModel
				{
					Index = i,
					Text = file.Entries[i],
				} );
			}

			dataGrid.ItemsSource = entries;

			var indexColumn = new DataGridTextColumn
			{
				Header = "Index",
				Binding = new Avalonia.Data.Binding( "Index" ),
				Width = DataGridLength.Auto,
			};
			dataGrid.Columns.Add( indexColumn );

			var textColumn = new DataGridTextColumn
			{
				Header = "Text",
				Binding = new Avalonia.Data.Binding( "Text" ),
				Width = new DataGridLength( 1, DataGridLengthUnitType.Star ),
			};
			dataGrid.Columns.Add( textColumn );

			Grid.SetRow( dataGrid, 1 );
			root.Children.Add( dataGrid );

			PreviewArea.Content = root;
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

			ShowTerrainMapPreview( data, name );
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

	private void ShowLocaleTextPreview( byte[] data, string name, string? sourcePath )
	{
		try
		{
			if ( data.Length % 2 != 0 )
			{
				SetTextPreview( $"[Locale text preview error: odd byte count in {name}]\n\n{BuildHexDump( data )}" );
				return;
			}

			var codeUnits = new ushort[data.Length / 2];
			for ( int i = 0; i < codeUnits.Length; i++ )
				codeUnits[i] = BitConverter.ToUInt16( data, i * 2 );

			var rawText = Encoding.Unicode.GetString( data );
			var rawLines = rawText.Replace( "\r\n", "\n" ).Split( '\n' );
			var codeLines = SplitLocaleCodeLines( codeUnits );
			string? pathLabel = sourcePath;
			if ( string.IsNullOrWhiteSpace( pathLabel ) )
				pathLabel = name;
			else
				pathLabel = pathLabel.Replace( '\\', '/' );
			var sb = new StringBuilder();
			sb.AppendLine( $"{name} ({pathLabel})" );
			sb.AppendLine( "Encoding: UTF-16LE locale text" );
			sb.AppendLine( $"Lines: {codeLines.Count}" );
			sb.AppendLine();

			for ( int i = 0; i < codeLines.Count; i++ )
			{
				var codeLine = codeLines[i];
				string rawLine = i < rawLines.Length ? rawLines[i].Replace( "\r", "" ) : string.Empty;
				string mappedLine = DecodeLocaleMultibyteLine( codeLine );

				sb.AppendLine( $"{i + 1,4}: raw   {rawLine}" );
				sb.AppendLine( $"      mb    {mappedLine}" );
				sb.AppendLine( $"      codes {string.Join( " ", codeLine.Select( value => $"{value:X4}" ) )}" );
			}

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[Locale text preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowBf4Preview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new BF4File( stream );
			var sb = new StringBuilder();
			sb.AppendLine( name );
			sb.AppendLine( $"Magic: {file.Magic}" );
			sb.AppendLine( $"Max glyph size: {file.MaxWidth}x{file.MaxHeight}" );
			sb.AppendLine( $"Glyph offsets: {file.Offsets.Count}" );
			sb.AppendLine( $"Parsed glyphs: {file.Glyphs.Count}" );
			sb.AppendLine();
			sb.AppendLine( "Glyphs:" );

			for ( int i = 0; i < Math.Min( file.Glyphs.Count, 96 ); i++ )
			{
				var glyph = file.Glyphs[i];
				sb.AppendLine(
					$"{i,3}: char=U+{glyph.CharacterCode:X4} {FormatGlyphChar( glyph.CharacterCode ),-8} " +
					$"size={glyph.Width}x{glyph.Height} advance={glyph.Advance} " +
					$"offset=({glyph.OffsetX},{glyph.OffsetY}) data={glyph.BitmapData.Length} " +
					$"unk=[0x{glyph.Unknown0:X4}, 0x{glyph.Unknown1:X8}, 0x{glyph.Unknown2:X8}]" );
			}

			if ( file.Glyphs.Count > 96 )
				sb.AppendLine( $"... {file.Glyphs.Count - 96} more glyph(s)" );

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[BF4 preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private void ShowRsePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new RseFile( stream );
			var program = RseProgram.Decode( file );
			SetRseCodexEntries( name, program.Instructions );

			var root = new StackPanel
			{
				Spacing = 0,
				Margin = new Thickness( 12 ),
			};

			// ─── Header ───────────────────────────────────────────
			root.Children.Add( new TextBlock
			{
				Text = $"═ {name}",
				FontFamily = "Monospace",
				FontSize = 14,
				FontWeight = FontWeight.Bold,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#61AFEF" ) ),
				Margin = new Thickness( 0, 0, 0, 8 ),
			} );

			if ( file.Strings.Length > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = $"Script: \"{file.Strings[0]}\"",
					FontFamily = "Monospace",
					FontSize = 12,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#98C379" ) ),
					Margin = new Thickness( 0, 0, 0, 8 ),
				} );
			}

			// ─── Memory layout ─────────────────────────────────────
			root.Children.Add( new TextBlock
			{
				Text = $"vars={file.VariableCount}  stack={file.StackSize}  limbo={file.LimboSize}  bounce={file.BounceSize}  walk={file.WalkSize}  words={file.Words.Length}",
				FontFamily = "Monospace",
				FontSize = 11,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#888888" ) ),
				Margin = new Thickness( 0, 0, 0, 12 ),
			} );

			// ─── Variable Names ────────────────────────────────────
			if ( file.VariableNames.Length > 0 )
			{
				root.Children.Add( new TextBlock
				{
					Text = "Variables:",
					FontFamily = "Monospace",
					FontSize = 12,
					FontWeight = FontWeight.Bold,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#E5C07B" ) ),
					Margin = new Thickness( 0, 0, 0, 4 ),
				} );

				for ( int i = 0; i < file.VariableNames.Length; i++ )
				{
					root.Children.Add( new TextBlock
					{
						Text = $"  [{i:D2}] {file.VariableNames[i]}",
						FontFamily = "Monospace",
						FontSize = 11,
						Foreground = Brushes.Gainsboro,
						Margin = new Thickness( 0, 0, 0, 2 ),
					} );
				}

				root.Children.Add( new TextBlock { Height = 12 } );
			}

			// ─── Disassembly ───────────────────────────────────────
			root.Children.Add( new TextBlock
			{
				Text = "Disassembly:",
				FontFamily = "Monospace",
				FontSize = 12,
				FontWeight = FontWeight.Bold,
				Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#E5C07B" ) ),
				Margin = new Thickness( 0, 0, 0, 6 ),
			} );

			foreach ( var instruction in program.Instructions )
			{
				var operands = instruction.Operands.Select( operand => FormatRseOperand( operand, file ) ).ToList();
				int opcode = (int)instruction.Opcode;
				string mnemonic = RseOpcodeInfo.GetName( opcode );
				string annotation = RseEventAnnotation( opcode, operands );

				var instructionPanel = new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Spacing = 4,
					Margin = new Thickness( 0, 0, 0, 3 ),
				};

				// Offset
				instructionPanel.Children.Add( new TextBlock
				{
					Text = $"[{instruction.WordOffset:D4}]",
					FontFamily = "Monospace",
					FontSize = 11,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#666666" ) ),
					MinWidth = 50,
				} );

				// Opcode/Mnemonic
				instructionPanel.Children.Add( new TextBlock
				{
					Text = mnemonic,
					FontFamily = "Monospace",
					FontSize = 11,
					FontWeight = FontWeight.SemiBold,
					Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#61AFEF" ) ),
					MinWidth = 120,
				} );

				// Operands
				if ( operands.Count > 0 )
				{
					var operandPanel = new StackPanel
					{
						Orientation = Orientation.Horizontal,
						Spacing = 2,
					};

					for ( int i = 0; i < operands.Count; i++ )
					{
						var op = operands[i];
						var color = op.StartsWith( "VAR[" ) ? "#E5C07B" :
									 op.StartsWith( "STR[" ) ? "#98C379" :
									 op.StartsWith( "ADDR[" ) ? "#C678DD" :
									 "#ABB2BF";

						operandPanel.Children.Add( new TextBlock
						{
							Text = op,
							FontFamily = "Monospace",
							FontSize = 11,
							Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( color ) ),
						} );

						if ( i < operands.Count - 1 )
							operandPanel.Children.Add( new TextBlock { Text = ",", Foreground = Brushes.Gray } );
					}

					instructionPanel.Children.Add( operandPanel );
				}

				root.Children.Add( instructionPanel );

				// Annotation
				if ( annotation.Length > 0 )
				{
					root.Children.Add( new TextBlock
					{
						Text = $"    ; {annotation}",
						FontFamily = "Monospace",
						FontSize = 10,
						Foreground = new SolidColorBrush( Avalonia.Media.Color.Parse( "#7F8490" ) ),
						Margin = new Thickness( 0, 0, 0, 3 ),
					} );
				}
			}

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#1a1a1a" ) ),
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[RSE preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static string FormatRseOperand( RseOperand operand, RseFile file )
	{
		if ( operand.Kind == RseOperandKind.Variable )
		{
			int idx = operand.Value;
			string vname = idx >= 0 && idx < file.VariableNames.Length ? file.VariableNames[idx] : $"var{idx}";
			return $"VAR[{idx}:{vname}]";
		}
		int val = operand.Value;
		return operand.Kind switch
		{
			RseOperandKind.String => $"STR[{val}:\"{(val < file.Strings.Length ? file.Strings[val] : "?")}\" ]",
			RseOperandKind.Address => $"ADDR[{val}]",
			_ => val.ToString()
		};
	}

	private static string RseEventAnnotation( int opcode, System.Collections.Generic.List<string> operands )
	{
		// Annotate EVENT and ADDOBJ with known semantic meanings
		if ( opcode == 13 || opcode == 14 ) // EVENT / EVENT_EXT
		{
			if ( operands.Count < 3 ) return "";
			if ( !int.TryParse( operands[0], out int type ) ) return "";
			if ( !int.TryParse( operands[2], out int value ) ) return "";
			// For EVENT 5 resolve the 0-based dialog_id to the SP_XXXX.mp2 filename.
			// id=N (0-based) → SP_{N+1:D4}.mp2 in global/Speech/speechHD.SDT.
			static string SpeechFile( int id ) => $"SP_{id + 1:D4}.mp2";
			return type switch
			{
				2  => $"camera-path node={operands[1]} dur={value}",
				4  => $"gate phase={value}",
				5  => $"dialog id={value} → {SpeechFile( value )}",
				_  => ""
			};
		}
		if ( opcode == 8 ) // ADDOBJ
		{
			if ( operands.Count < 1 ) return "";
			if ( !int.TryParse( operands[0], out int type ) ) return "";
			return type switch
			{
				1  => "OBJ_PTCL / OBJ_SOUND_LOC_AMB",
				3  => "OBJ_SOUND_LOC_RID",
				5  => "OBJ_SOUND_GLO_RID",
				6  => "OBJ_SOUND_GLO_KID",
				7  => "OBJ_SOUND_GLO_STA",
				8  => "OBJ_SOUND_GLO_AMB",
				9  => "OBJ_SOUND_GLO_UI",
				11 => "OBJ_SOUND_GLO_BMP",
				_  => ""
			};
		}
		return "";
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

	private void ShowSdtPreview( byte[] data, string? sourcePath )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var archive = new SdtArchive( stream );

			var root = new DockPanel
			{
				Margin = new Thickness( 12 ),
				LastChildFill = true,
			};
			bool showSpeechMetadata = IsSpeechArchive( sourcePath );

			var exportAll = new Button
			{
				Content = "Export all tracks…",
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness( 0, 0, 0, 10 ),
			};
			exportAll.Click += async (_, __) => await SdtExportAllTracks( archive );
			DockPanel.SetDock( exportAll, Dock.Top );
			root.Children.Add( exportAll );

			var dataGrid = new DataGrid
			{
				AutoGenerateColumns = false,
				IsReadOnly = true,
				GridLinesVisibility = DataGridGridLinesVisibility.All,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Stretch,
				MinHeight = 180,
			};

			Regex digits = new( @"\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant );
			string PadNumbers( string s ) => s == null ? "" : digits.Replace( s, m => m.Value.PadLeft( 10, '0' ) );

			var tracks = new List<SdtTrackViewModel>();
			foreach ( var track in archive.soundFiles
				.OrderBy( t => PadNumbers( t.Name ), StringComparer.OrdinalIgnoreCase )
				.ThenBy( t => t.Name ?? "", StringComparer.OrdinalIgnoreCase ) )
			{
				SpeechTrackCatalog.TryGet( track.Name, out var info );
				var vm = new SdtTrackViewModel
				{
					Name = track.Name ?? "",
					Speaker = showSpeechMetadata ? info.Speaker : null,
					Description = showSpeechMetadata ? info.Description : null,
					Category = showSpeechMetadata ? info.Category : null,
					Type = track.SoundType.ToString(),
					Bytes = $"{track.SoundData.Length:N0}",
					SoundFile = track,
				};
				tracks.Add( vm );
			}

			dataGrid.ItemsSource = tracks;

			var nameColumn = new DataGridTextColumn
			{
				Header = "Track",
				Binding = new Avalonia.Data.Binding( "Name" ),
				Width = new DataGridLength( 2.1, DataGridLengthUnitType.Star ),
			};
			dataGrid.Columns.Add( nameColumn );

			if ( showSpeechMetadata )
			{
				var speakerColumn = new DataGridTextColumn
				{
					Header = "Speaker",
					Binding = new Avalonia.Data.Binding( "Speaker" ),
					Width = new DataGridLength( 1.2, DataGridLengthUnitType.Star ),
				};
				dataGrid.Columns.Add( speakerColumn );

				var descriptionColumn = new DataGridTextColumn
				{
					Header = "Description",
					Binding = new Avalonia.Data.Binding( "Description" ),
					Width = new DataGridLength( 3.4, DataGridLengthUnitType.Star ),
				};
				dataGrid.Columns.Add( descriptionColumn );

				var categoryColumn = new DataGridTextColumn
				{
					Header = "Category",
					Binding = new Avalonia.Data.Binding( "Category" ),
					Width = new DataGridLength( 1.1, DataGridLengthUnitType.Star ),
				};
				dataGrid.Columns.Add( categoryColumn );
			}

			var typeColumn = new DataGridTextColumn
			{
				Header = "Type",
				Binding = new Avalonia.Data.Binding( "Type" ),
				Width = DataGridLength.Auto,
			};
			dataGrid.Columns.Add( typeColumn );

			var bytesColumn = new DataGridTextColumn
			{
				Header = "Bytes",
				Binding = new Avalonia.Data.Binding( "Bytes" ),
				Width = DataGridLength.Auto,
			};
			dataGrid.Columns.Add( bytesColumn );

			var playColumn = new DataGridTemplateColumn
			{
				Header = "",
				Width = DataGridLength.Auto,
			};
			playColumn.CellTemplate = new FuncDataTemplate<SdtTrackViewModel>( (vm, _) =>
			{
				var playButton = new Button
				{
					Content = "Play",
					Margin = new Thickness( 0, 2, 6, 2 ),
				};
				playButton.Click += async (_, __) => await SdtPlayTrack( vm.SoundFile );
				return playButton;
			} );
			dataGrid.Columns.Add( playColumn );

			var exportColumn = new DataGridTemplateColumn
			{
				Header = "",
				Width = DataGridLength.Auto,
			};
			exportColumn.CellTemplate = new FuncDataTemplate<SdtTrackViewModel>( (vm, _) =>
			{
				var exportButton = new Button
				{
					Content = "Export…",
					Margin = new Thickness( 0, 2, 0, 2 ),
				};
				exportButton.Click += async (_, __) => await SdtExportTrack( vm.SoundFile );
				return exportButton;
			} );
			dataGrid.Columns.Add( exportColumn );

			root.Children.Add( dataGrid );
			PreviewArea.Content = root;
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[SDT preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static bool IsSpeechArchive( string? sourcePath )
	{
		if ( string.IsNullOrWhiteSpace( sourcePath ) )
			return false;

		var normalized = sourcePath
			.Replace( '\\', '/' )
			.ToLowerInvariant();
		return normalized.EndsWith( "speechhd.sdt", StringComparison.Ordinal )
			&& normalized.Contains( "speech", StringComparison.Ordinal );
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

	private void ShowBfumPreview( byte[] data )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var reader = new BFUMReader( stream );
			var chars = reader.CharacterArray();
			var sb = new StringBuilder();
			sb.AppendLine( $"Encoding marker: 0x{reader.EncodingMarker:X4}" );
			sb.AppendLine( $"Character count: {reader.CharacterCount}" );
			sb.AppendLine();
			for ( int i = 0; i < chars.Count; i++ )
				sb.AppendLine( $"{i,4}: U+{(int)chars[i]:X4} '{chars[i]}'" );
			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[BFUM preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static bool IsLocaleTextFile( string? path )
	{
		if ( string.IsNullOrWhiteSpace( path ) )
			return false;

		var normalized = path.Replace( '\\', '/' );
		return normalized.IndexOf( "/Language/", StringComparison.OrdinalIgnoreCase ) >= 0
			&& normalized.EndsWith( ".txt", StringComparison.OrdinalIgnoreCase );
	}

	private static List<List<ushort>> SplitLocaleCodeLines( IReadOnlyList<ushort> codeUnits )
	{
		var lines = new List<List<ushort>>();
		var current = new List<ushort>();
		foreach ( var value in codeUnits )
		{
			if ( value == 0x000D )
				continue;

			if ( value == 0x000A )
			{
				lines.Add( current );
				current = new List<ushort>();
				continue;
			}

			current.Add( value );
		}

		if ( current.Count > 0 || lines.Count == 0 )
			lines.Add( current );

		return lines;
	}

	private static string DecodeLocaleMultibyteLine( IEnumerable<ushort> codeLine )
	{
		var sb = new StringBuilder();
		foreach ( var value in codeLine )
		{
			if ( ( value & 0xFF00 ) != 0xFF00 )
			{
				sb.Append( value is >= 32 and < 127 ? (char)value : '?' );
				continue;
			}

			byte code = (byte)( value & 0x00FF );
			if ( LocaleMultibyteTable.Value.TryGetValue( code, out var mapped ) )
				sb.Append( char.IsControl( mapped ) ? '?' : mapped );
			else
				sb.Append( '?' );
		}

		return sb.ToString();
	}

	private static IReadOnlyDictionary<byte, char> BuildLocaleMultibyteTable()
	{
		var map = new Dictionary<byte, char>();
		try
		{
			var relativePath = Path.Combine( "OGData", "Data", "Language", "French", "MBToUni.dat" );
			string path = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", "..", relativePath ) );
			if ( !File.Exists( path ) )
				return map;

			using var stream = File.OpenRead( path );
			var reader = new BFMUReader( stream );
			var chars = reader.CharacterArray();
			for ( int i = 0; i < chars.Count && i < 255; i++ )
				map[(byte)( i + 1 )] = chars[i];
		}
		catch
		{
			return map;
		}

		return map;
	}

	private static string FormatGlyphChar( ushort charCode )
	{
		char ch = (char)charCode;
		return char.IsControl( ch ) || char.IsWhiteSpace( ch ) && ch != ' '
			? $"'{GetEscapedChar( ch )}'"
			: $"'{ch}'";
	}

	private static string GetEscapedChar( char ch ) => ch switch
	{
		'\r' => "\\r",
		'\n' => "\\n",
		'\t' => "\\t",
		_ => $"\\u{(int)ch:X4}"
	};
}
