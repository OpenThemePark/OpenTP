using System;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	private void ShowPlbPreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new PlbFile( stream );

			var root = new StackPanel
			{
				Margin = new Thickness( 12 ),
				Spacing = 12,
			};

			var summary = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions( "220,*" ),
			};

			int row = 0;
			AddInfoRow( summary, ref row, "File", name );
			AddInfoRow( summary, ref row, "Primary entries", file.EntryCount.ToString() );
			AddInfoRow( summary, ref row, "Primary record size", $"{file.RecordSize} bytes" );
			AddInfoRow(
				summary,
				ref row,
				"Primary layout",
				$"controls={PlbFile.PrimaryPaletteOffset} bytes, palette={PlbFile.PrimaryPaletteSize} bytes, name={PlbFile.PrimaryNameSize} bytes" );
			AddInfoRow( summary, ref row, "Auxiliary entries", file.AuxiliaryEntryCount.ToString() );
			AddInfoRow( summary, ref row, "Auxiliary record size", $"{file.AuxiliaryRecordSize} bytes" );
			AddInfoRow( summary, ref row, "Footer bytes", file.FooterData.Length.ToString() );
			AddInfoRow( summary, ref row, "Footer words", FormatPlbFooterWords( file ) );
			AddInfoRow( summary, ref row, "Matches Tp2 layout", file.LooksLikeTp2Layout().ToString() );
			byte[]? image = null;
			try
			{
				image = PlbNativeTable.Build( file );
			}
			catch ( InvalidDataException )
			{
				// Other layouts remain inspectable as raw data.
			}
			if ( image is null )
				AddInfoRow( summary, ref row, "Loader comparison", "Raw only — requires the complete Tp2 layout." );
			else
			{
				int changed = file.Entries.SelectMany( x => x.RawData )
					.Concat( file.AuxiliaryEntries.SelectMany( x => x.RawData ) )
					.Zip( image ).Count( pair => pair.First != pair.Second );
				AddInfoRow( summary, ref row, "Raw → normalized", $"{changed} changed bytes / {image.Length} • C# projection of 006580e0, not live memory" );
			}
			root.Children.Add( summary );

			root.Children.Add( new TextBlock
			{
				Text = "Palette visuals are derived from each entry's 16-color ramp. They help inspect color timing, but they are not a full runtime particle simulation.",
				TextWrapping = TextWrapping.Wrap,
				Foreground = Brushes.Gray,
			} );

			var layout = new Grid
			{
				ColumnDefinitions = new ColumnDefinitions( "320,4,*" ),
				MinHeight = 520,
			};

			var navigator = new StackPanel
			{
				Spacing = 8,
			};

			navigator.Children.Add( CreatePlbSectionTitle( "Primary Particles" ) );
			var primaryList = new ListBox
			{
				Height = 360,
				HorizontalAlignment = HorizontalAlignment.Stretch,
			};
			foreach ( var entry in file.Entries )
			{
				primaryList.Items.Add( new ListBoxItem
				{
					Content = BuildPlbPrimaryListItem( entry ),
					Tag = entry,
				} );
			}
			navigator.Children.Add( primaryList );

			ListBox? auxiliaryList = null;
			if ( file.AuxiliaryEntries.Count > 0 )
			{
				navigator.Children.Add( CreatePlbSectionTitle( "Auxiliary Effects" ) );
				auxiliaryList = new ListBox
				{
					Height = 180,
					HorizontalAlignment = HorizontalAlignment.Stretch,
				};
				foreach ( var entry in file.AuxiliaryEntries )
				{
					auxiliaryList.Items.Add( new ListBoxItem
					{
						Content = BuildPlbAuxiliaryListItem( entry ),
						Tag = entry,
					} );
				}
				navigator.Children.Add( auxiliaryList );
			}

			var detailHost = new ContentControl();
			detailHost.Content = BuildPlbFileOverview( file );

			var detailScroll = new ScrollViewer
			{
				Content = detailHost,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};

			bool syncingSelection = false;
			primaryList.SelectionChanged += (_, __) =>
			{
				if ( syncingSelection )
					return;
				if ( primaryList.SelectedItem is not ListBoxItem item || item.Tag is not PlbFile.Entry entry )
					return;

				syncingSelection = true;
				if ( auxiliaryList != null )
					auxiliaryList.SelectedIndex = -1;
				syncingSelection = false;

				detailHost.Content = BuildPlbPrimaryDetail( entry, file.RecordSize, image );
			};

			if ( auxiliaryList != null )
			{
				auxiliaryList.SelectionChanged += (_, __) =>
				{
					if ( syncingSelection )
						return;
					if ( auxiliaryList.SelectedItem is not ListBoxItem item || item.Tag is not PlbFile.AuxiliaryEntry entry )
						return;

					syncingSelection = true;
					primaryList.SelectedIndex = -1;
					syncingSelection = false;

					detailHost.Content = BuildPlbAuxiliaryDetail( entry, file.AuxiliaryRecordSize, image );
				};
			}

			if ( primaryList.Items.Count > 0 )
				primaryList.SelectedIndex = 0;

			var splitter = new GridSplitter
			{
				Width = 4,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#2a2a2a" ) ),
			};

			layout.Children.Add( navigator );
			layout.Children.Add( splitter );
			layout.Children.Add( detailScroll );

			Grid.SetColumn( navigator, 0 );
			Grid.SetColumn( detailScroll, 2 );
			Grid.SetColumn( splitter, 1 );

			root.Children.Add( layout );

			PreviewArea.Content = new ScrollViewer
			{
				Content = root,
				HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			};
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[PLB preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private Control BuildPlbFileOverview( PlbFile file )
	{
		var panel = new StackPanel
		{
			Spacing = 10,
		};

		panel.Children.Add( CreatePlbSectionTitle( "Inspector Overview" ) );
		panel.Children.Add( new TextBlock
		{
			Text = "Select a primary particle or auxiliary effect on the left to inspect its palette, control words, and raw record bytes.",
			TextWrapping = TextWrapping.Wrap,
			Foreground = Brushes.LightGray,
		} );

		if ( file.Entries.Count > 0 )
		{
			var firstNamed = file.Entries
				.Where( entry => !string.IsNullOrWhiteSpace( entry.Name ) )
				.Take( 12 )
				.Select( entry => $"[{entry.Index:D3}] {DisplayOrPlaceholder( entry.Name )}" );

			panel.Children.Add( CreatePlbSectionTitle( "Named Primary Entries" ) );
			panel.Children.Add( CreateMonospaceBlock( string.Join( Environment.NewLine, firstNamed ) ) );
		}

		if ( file.AuxiliaryEntries.Count > 0 )
		{
			panel.Children.Add( CreatePlbSectionTitle( "Auxiliary Names" ) );
			panel.Children.Add( CreateMonospaceBlock( string.Join(
				Environment.NewLine,
				file.AuxiliaryEntries.Select( entry => $"[{entry.Index:D2}] {DisplayOrPlaceholder( entry.Name )}" ) ) ) );
		}

		return panel;
	}

	private Control BuildPlbPrimaryListItem( PlbFile.Entry entry )
	{
		var panel = new StackPanel
		{
			Spacing = 4,
			Margin = new Thickness( 2 ),
		};

		panel.Children.Add( new TextBlock
		{
			Text = $"[{entry.Index:D3}] {DisplayOrPlaceholder( entry.Name )}",
			FontFamily = "Monospace",
			Foreground = Brushes.Gainsboro,
		} );
		panel.Children.Add( new Image
		{
			Source = BuildPlbPaletteBitmap( entry.Palette, 220, 16 ),
			Width = 220,
			Height = 16,
			Stretch = Stretch.Fill,
			HorizontalAlignment = HorizontalAlignment.Left,
		} );
		panel.Children.Add( new TextBlock
		{
			Text = $"nz={entry.NonZeroControlWordCount}  flag=0x{entry.GetWord( 4 ):X8}",
			FontFamily = "Monospace",
			Foreground = Brushes.Gray,
		} );

		return panel;
	}

	private Control BuildPlbAuxiliaryListItem( PlbFile.AuxiliaryEntry entry )
	{
		int nonZeroWords = entry.ControlWords.Count( value => value != 0 );
		return new StackPanel
		{
			Spacing = 2,
			Margin = new Thickness( 2 ),
			Children =
			{
				new TextBlock
				{
					Text = $"[{entry.Index:D2}] {DisplayOrPlaceholder( entry.Name )}",
					FontFamily = "Monospace",
					Foreground = Brushes.Gainsboro,
				},
				new TextBlock
				{
					Text = $"non-zero control words={nonZeroWords}",
					FontFamily = "Monospace",
					Foreground = Brushes.Gray,
				},
			},
		};
	}

	private void AddPlbComparison( Grid summary, ref int row, byte[] raw, byte[]? image, int start, int field, int length )
	{
		if ( image is null )
			return;
		string before = BitConverter.ToString( raw, field, length ).Replace( '-', ' ' );
		string after = BitConverter.ToString( image, start + field, length ).Replace( '-', ' ' );
		AddInfoRow( summary, ref row, $"+0x{field:X2}  raw → normalized", $"{before} → {after}    @ 0x{0xae0fa8 + start + field:X8}" );
	}

	private Control BuildPlbPrimaryDetail( PlbFile.Entry entry, int recordSize, byte[]? image )
	{
		var panel = new StackPanel
		{
			Spacing = 10,
		};

		panel.Children.Add( CreatePlbSectionTitle( $"Primary Particle [{entry.Index:D3}] {DisplayOrPlaceholder( entry.Name )}" ) );

		var summary = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions( "220,*" ),
		};
		int row = 0;
		AddInfoRow( summary, ref row, "Name", DisplayOrPlaceholder( entry.Name ) );
		AddPlbComparison( summary, ref row, entry.RawData, image, entry.Index * recordSize, 0, 2 );
		AddPlbComparison( summary, ref row, entry.RawData, image, entry.Index * recordSize, 0xa2, 2 );
		AddInfoRow( summary, ref row, "Record size", $"{recordSize} bytes" );
		AddInfoRow( summary, ref row, "Control bytes", PlbFile.PrimaryPaletteOffset.ToString() );
		AddInfoRow( summary, ref row, "Non-zero control words", entry.NonZeroControlWordCount.ToString() );
		AddInfoRow( summary, ref row, "Flag word (w04)", $"0x{entry.GetWord( 4 ):X8}" );
		AddInfoRow( summary, ref row, "Padding bytes", entry.PaddingBytes.Length.ToString() );
		panel.Children.Add( summary );

		var visuals = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions( "180,*" ),
		};

		var spritePreview = new Image
		{
			Source = BuildPlbSpriteBitmap( entry.Palette, 144 ),
			Width = 144,
			Height = 144,
			Stretch = Stretch.Fill,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness( 8 ),
		};
		visuals.Children.Add( new Border
		{
			Background = new SolidColorBrush( Avalonia.Media.Color.Parse( "#0b0b0b" ) ),
			BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#303030" ) ),
			BorderThickness = new Thickness( 1 ),
			CornerRadius = new CornerRadius( 6 ),
			Child = spritePreview,
		} );

		var palettePanel = new StackPanel
		{
			Spacing = 8,
			Margin = new Thickness( 16, 0, 0, 0 ),
		};
		palettePanel.Children.Add( CreatePlbSectionTitle( "Palette Ramp" ) );
		palettePanel.Children.Add( new Image
		{
			Source = BuildPlbPaletteBitmap( entry.Palette, 360, 28 ),
			Width = 360,
			Height = 28,
			Stretch = Stretch.Fill,
			HorizontalAlignment = HorizontalAlignment.Left,
		} );

		var swatchPanel = new WrapPanel
		{
			Margin = new Thickness( 0, 0, 0, 0 ),
		};
		for ( int i = 0; i < entry.Palette.Length; i++ )
		{
			var color = entry.Palette[i];
			swatchPanel.Children.Add( new StackPanel
			{
				Spacing = 2,
				Children =
				{
					new Border
					{
						Width = 22,
						Height = 22,
						CornerRadius = new CornerRadius( 3 ),
						Background = new SolidColorBrush( ToAvaloniaColor( color ) ),
						BorderBrush = new SolidColorBrush( Avalonia.Media.Color.Parse( "#404040" ) ),
						BorderThickness = new Thickness( 1 ),
						Margin = new Thickness( 0, 0, 0, 2 ),
					},
					new TextBlock
					{
						Text = i.ToString( "D2" ),
						FontFamily = "Monospace",
						FontSize = 10,
						Foreground = Brushes.Gray,
						HorizontalAlignment = HorizontalAlignment.Center,
					},
				},
				Margin = new Thickness( 0, 0, 6, 6 ),
			} );
		}

		palettePanel.Children.Add( swatchPanel );
		palettePanel.Children.Add( new TextBlock
		{
			Text = $"edge={entry.Palette.First().Hex}  center={entry.Palette.Last().Hex}",
			FontFamily = "Monospace",
			Foreground = Brushes.Gray,
		} );

		visuals.Children.Add( palettePanel );
		Grid.SetColumn( palettePanel, 1 );
		panel.Children.Add( visuals );

		panel.Children.Add( CreatePlbSectionTitle( "Non-Zero Control Words" ) );
		panel.Children.Add( CreateMonospaceBlock( BuildPlbInterpretedWords( entry.ControlWords, nonZeroOnly: true ) ) );

		panel.Children.Add( CreatePlbSectionTitle( "All Record Words" ) );
		panel.Children.Add( CreateMonospaceBlock( BuildPlbPackedWordRows( entry.Words ) ) );

		panel.Children.Add( CreatePlbSectionTitle( "Raw Record Hex" ) );
		panel.Children.Add( CreateMonospaceBlock( BuildHexDump( entry.RawData ) ) );

		return panel;
	}

	private Control BuildPlbAuxiliaryDetail( PlbFile.AuxiliaryEntry entry, int recordSize, byte[]? image )
	{
		var panel = new StackPanel
		{
			Spacing = 10,
		};

		panel.Children.Add( CreatePlbSectionTitle( $"Auxiliary Effect [{entry.Index:D2}] {DisplayOrPlaceholder( entry.Name )}" ) );

		var summary = new Grid
		{
			ColumnDefinitions = new ColumnDefinitions( "220,*" ),
		};
		int row = 0;
		AddInfoRow( summary, ref row, "Name", DisplayOrPlaceholder( entry.Name ) );
		AddPlbComparison( summary, ref row, entry.RawData, image, 105 * 320 + entry.Index * recordSize, 0, 4 );
		AddInfoRow( summary, ref row, "Record size", $"{recordSize} bytes" );
		AddInfoRow( summary, ref row, "Control bytes", PlbFile.AuxiliaryNameOffset.ToString() );
		AddInfoRow( summary, ref row, "Non-zero control words", entry.ControlWords.Count( value => value != 0 ).ToString() );
		AddInfoRow( summary, ref row, "Padding bytes", entry.PaddingBytes.Length.ToString() );
		panel.Children.Add( summary );

		panel.Children.Add( CreatePlbSectionTitle( "Non-Zero Control Words" ) );
		panel.Children.Add( CreateMonospaceBlock( BuildPlbInterpretedWords( entry.ControlWords, nonZeroOnly: true ) ) );

		panel.Children.Add( CreatePlbSectionTitle( "All Record Words" ) );
		panel.Children.Add( CreateMonospaceBlock( BuildPlbPackedWordRows( entry.Words ) ) );

		panel.Children.Add( CreatePlbSectionTitle( "Raw Record Hex" ) );
		panel.Children.Add( CreateMonospaceBlock( BuildHexDump( entry.RawData ) ) );

		return panel;
	}

	private static TextBlock CreatePlbSectionTitle( string text )
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = "Monospace",
			FontSize = 14,
			Foreground = Brushes.Gainsboro,
		};
	}

	private static string FormatPlbFooterWords( PlbFile file )
	{
		if ( file.FooterWords.Length == 0 )
			return file.FooterData.Length == 0 ? "(none)" : $"{file.FooterData.Length} trailing bytes";

		return string.Join( ", ", file.FooterWords.Select( value => $"0x{value:X8}" ) );
	}

	private static string BuildPlbInterpretedWords( uint[] words, bool nonZeroOnly )
	{
		var sb = new StringBuilder();

		for ( int i = 0; i < words.Length; i++ )
		{
			uint value = words[i];
			if ( nonZeroOnly && value == 0 )
				continue;

			sb.Append( "w" );
			sb.Append( i.ToString( "D2" ) );
			sb.Append( "  hex=0x" );
			sb.Append( value.ToString( "X8" ) );
			sb.Append( "  u32=" );
			sb.Append( value.ToString().PadLeft( 10 ) );
			sb.Append( "  i32=" );
			sb.Append( unchecked( (int)value ).ToString().PadLeft( 11 ) );
			sb.Append( "  f32=" );
			sb.Append( FormatPlbFloat( value ) );
			sb.AppendLine();
		}

		return sb.Length == 0 ? "(all zero)" : sb.ToString();
	}

	private static string BuildPlbPackedWordRows( uint[] words )
	{
		if ( words.Length == 0 )
			return "(no words)";

		var sb = new StringBuilder();
		for ( int i = 0; i < words.Length; i += 4 )
		{
			sb.Append( "w" );
			sb.Append( i.ToString( "D2" ) );
			sb.Append( ": " );

			for ( int j = 0; j < 4 && i + j < words.Length; j++ )
			{
				if ( j > 0 )
					sb.Append( "  " );

				sb.Append( "0x" );
				sb.Append( words[i + j].ToString( "X8" ) );
			}

			sb.AppendLine();
		}

		return sb.ToString();
	}

	private static string FormatPlbFloat( uint value )
	{
		float floatValue = BitConverter.Int32BitsToSingle( unchecked( (int)value ) );
		if ( float.IsNaN( floatValue ) )
			return "NaN";
		if ( float.IsPositiveInfinity( floatValue ) )
			return "+Inf";
		if ( float.IsNegativeInfinity( floatValue ) )
			return "-Inf";
		if ( Math.Abs( floatValue ) >= 1000f || ( Math.Abs( floatValue ) > 0f && Math.Abs( floatValue ) < 0.01f ) )
			return floatValue.ToString( "0.###E+0" );
		return floatValue.ToString( "0.###" );
	}

	private Bitmap BuildPlbPaletteBitmap( PlbFile.ColorKey[] palette, int width, int height )
	{
		var rgba = new byte[width * height * 4];
		if ( palette.Length == 0 )
			return CreateBitmapFromRgba( rgba, width, height );

		for ( int y = 0; y < height; y++ )
		{
			for ( int x = 0; x < width; x++ )
			{
				double t = width <= 1 ? 0d : x / (double)( width - 1 );
				var color = SamplePlbPalette( palette, t );
				int dst = ( y * width + x ) * 4;
				rgba[dst + 0] = color.R;
				rgba[dst + 1] = color.G;
				rgba[dst + 2] = color.B;
				rgba[dst + 3] = color.A;
			}
		}

		return CreateBitmapFromRgba( rgba, width, height );
	}

	private Bitmap BuildPlbSpriteBitmap( PlbFile.ColorKey[] palette, int size )
	{
		var rgba = new byte[size * size * 4];
		double center = ( size - 1 ) / 2d;
		double radius = size * 0.46d;

		for ( int y = 0; y < size; y++ )
		{
			for ( int x = 0; x < size; x++ )
			{
				double dx = ( x - center ) / radius;
				double dy = ( y - center ) / radius;
				double distance = Math.Sqrt( dx * dx + dy * dy );
				if ( distance > 1d )
					continue;

				double radial = Math.Clamp( distance, 0d, 1d );
				double falloff = Math.Pow( 1d - radial, 0.8d );
				double flicker = 0.85d + ( Math.Sin( ( dx * 7d ) + ( dy * 11d ) ) * 0.15d );
				var color = SamplePlbPalette( palette, radial );

				int dst = ( y * size + x ) * 4;
				rgba[dst + 0] = (byte)Math.Clamp( color.R * flicker, 0d, 255d );
				rgba[dst + 1] = (byte)Math.Clamp( color.G * flicker, 0d, 255d );
				rgba[dst + 2] = (byte)Math.Clamp( color.B * flicker, 0d, 255d );
				rgba[dst + 3] = (byte)Math.Clamp( color.A * falloff, 0d, 255d );
			}
		}

		return CreateBitmapFromRgba( rgba, size, size );
	}

	private static Avalonia.Media.Color SamplePlbPalette( PlbFile.ColorKey[] palette, double t )
	{
		if ( palette.Length == 0 )
			return Avalonia.Media.Color.FromArgb( 0, 0, 0, 0 );
		if ( palette.Length == 1 )
			return ToAvaloniaColor( palette[0] );

		double scaled = Math.Clamp( t, 0d, 1d ) * ( palette.Length - 1 );
		int leftIndex = (int)Math.Floor( scaled );
		int rightIndex = Math.Min( palette.Length - 1, leftIndex + 1 );
		double blend = scaled - leftIndex;

		var left = palette[leftIndex];
		var right = palette[rightIndex];

		byte Lerp( byte a, byte b ) => (byte)Math.Round( a + ( ( b - a ) * blend ) );

		return Avalonia.Media.Color.FromArgb(
			Lerp( left.A, right.A ),
			Lerp( left.R, right.R ),
			Lerp( left.G, right.G ),
			Lerp( left.B, right.B ) );
	}

	private static Avalonia.Media.Color ToAvaloniaColor( PlbFile.ColorKey color )
	{
		return Avalonia.Media.Color.FromArgb( color.A, color.R, color.G, color.B );
	}
}
