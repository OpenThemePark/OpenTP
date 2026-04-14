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

	private void ShowRsePreview( byte[] data, string name )
	{
		try
		{
			using var stream = new MemoryStream( data, writable: false );
			var file = new RseFile( stream );
			var sb = new StringBuilder();

			// ─── Header ───────────────────────────────────────────
			sb.AppendLine( $"═ {name}" );
			if ( file.Strings.Length > 0 )
				sb.AppendLine( $"Script: \"{file.Strings[0]}\"" );
			sb.AppendLine();

			// ─── Memory layout ─────────────────────────────────────
			sb.AppendLine( $"vars={file.VariableCount}  stack={file.StackSize}  limbo={file.LimboSize}  bounce={file.BounceSize}  walk={file.WalkSize}  words={file.Words.Length}" );
			sb.AppendLine();

			// ─── Variable Names ────────────────────────────────────
			if ( file.VariableNames.Length > 0 )
			{
				sb.AppendLine( "Variables:" );
				for ( int i = 0; i < file.VariableNames.Length; i++ )
					sb.AppendLine( $"  [{i}] {file.VariableNames[i]}" );
				sb.AppendLine();
			}

			// ─── Disassembly ───────────────────────────────────────
			sb.AppendLine( "Disassembly:" );
			var words = file.Words;
			int wi = 0;
			while ( wi < words.Length )
			{
				uint w = words[wi];
				if ( !RseFile.IsOpcodeWord( w ) ) { wi++; continue; }

				int opcode = RseFile.WordValue( w );
				int wordOffset = wi;
				var operands = new System.Collections.Generic.List<string>();
				wi++;

				while ( wi < words.Length && !RseFile.IsOpcodeWord( words[wi] ) )
				{
					operands.Add( FormatRseOperand( words[wi], file ) );
					wi++;
				}

				string mnemonic = RseOpcodeName( opcode );
				string ops = operands.Count > 0 ? "  " + string.Join( ", ", operands ) : "";
				string annotation = RseEventAnnotation( opcode, operands );
				string annotStr = annotation.Length > 0 ? $"  ; {annotation}" : "";

				sb.AppendLine( $"  [{wordOffset:D4}] {mnemonic,-20}{ops}{annotStr}" );
			}

			SetTextPreview( sb.ToString() );
		}
		catch ( Exception ex )
		{
			SetTextPreview( $"[RSE preview error: {ex.Message}]\n\n{BuildHexDump( data )}" );
		}
	}

	private static string FormatRseOperand( uint w, RseFile file )
	{
		if ( RseFile.IsVariableWord( w ) )
		{
			int idx = RseFile.WordValue( w );
			string vname = idx >= 0 && idx < file.VariableNames.Length ? file.VariableNames[idx] : $"var{idx}";
			return $"VAR[{idx}:{vname}]";
		}
		int mode = RseFile.ImmediateMode( w );
		int val  = RseFile.WordValue( w );
		return mode switch
		{
			1 => $"STR[{val}:\"{(val < file.Strings.Length ? file.Strings[val] : "?")}\" ]",
			2 => $"ADDR[{val}]",
			_ => RseFile.LiteralValue( w ).ToString()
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

	private static string RseOpcodeName( int op ) => op switch
	{
		0   => "NOP",         1   => "CRIT_LOCK",    2   => "CRIT_UNLOCK",
		3   => "COPY",        4   => "SETLV",         5   => "SUB",
		6   => "ENDSLICE",    7   => "GETTIME",       8   => "ADDOBJ",
		9   => "ADDOBJ_EXT",  10  => "KILLOBJ",       11  => "FADEOBJ",
		12  => "SETOBJPARAM", 13  => "EVENT",         14  => "EVENT_EXT",
		15  => "FLUSHANIM",   16  => "TRIGANIM",      17  => "WAITANIM",
		18  => "LOOPANIM",    19  => "TRIGWAITANIM",  20  => "GETANIM",
		21  => "TRIGANIMSPEED",22 => "FLUSHANIM_CH",  23  => "TRIGANIM_CH",
		24  => "WAITANIM_CH", 25  => "LOOPANIM_CH",   26  => "TRIGWAITANIM_CH",
		27  => "GETANIM_CH",  28  => "RAND",          29  => "JSR",
		30  => "RETURN",      31  => "BRANCH",        32  => "BRANCH_Z",
		33  => "BRANCH_NZ",   34  => "BRANCH_NV",     35  => "BRANCH_PV",
		36  => "DBGMSG",      37  => "NAME",          38  => "TEST",
		39  => "CMP",         40  => "PUSH",          41  => "POP",
		42  => "HUSH",        43  => "HOP",           44  => "WAIT",
		45  => "WAITABS",     46  => "WAIT4ANIM",     47  => "ADD",
		48  => "MULT",        49  => "DIV",           50  => "MOD",
		51  => "TURBO",       52  => "END",           53  => "TOUR",
		54  => "BUMP",        55  => "COAST",         56  => "ADDHEAD",
		57  => "DELHEAD",     58  => "LIMBO",         59  => "UNLIMBO",
		60  => "FORCEUNLIMBO",61  => "INLIMBO",       62  => "LIMBOSPACE",
		63  => "SPAWNCHILD",  64  => "SPAWNSOUND",    65  => "REMOVECHILD",
		66  => "SETVARINCHILD",67 => "GETVARINCHILD", 68  => "SETVARINPARENT",
		69  => "GETVARINPARENT",70 => "BOUNCESETNODE",71  => "BOUNCESETBASE",
		72  => "BOUNCE",      73  => "UNBOUNCE",      74  => "FORCEUNBOUNCE",
		75  => "BOUNCING",    76  => "WALKON",        77  => "WALKOFF",
		78  => "WALKGET",     79  => "WALKST_FLOAT",  80  => "WALKFLOATSTAT",
		81  => "WALKFLOATSTOP",82 => "ENABLELIGHT",   83  => "DISABLELIGHT",
		84  => "SETLIGHT",    85  => "COLOURLIGHT",   86  => "STARTSCREAM",
		87  => "STOPSCREAM",  88  => "SINGLESCREAM",  89  => "SCREAMLEVEL",
		90  => "FINDSCRIPTRAND",91 => "GETREMOTEVAR", 92  => "SETREMOTEVAR",
		93  => "REPAIREFFECT",94  => "GETCUSTPTCLCODE",95 => "SETTIMER",
		96  => "GETTIMER",    97  => "YEAR",          98  => "MONTH",
		99  => "DAY",         100 => "HOUR",          101 => "MIN",
		102 => "SEC",         103 => "SETREVERB",     104 => "DIPMUSIC",
		105 => "SPARK",
		_   => $"OP_{op}"
	};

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
