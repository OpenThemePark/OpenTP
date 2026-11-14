using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace OpenTP.FileTools;

public partial class MainWindow
{
	// Only literal mesh/script/cache filenames are evidence. Numeric IDs never imply paths.
	private static readonly Regex SamRelatedLiteral = new(
		@"^\s*(?<key>[A-Za-z0-9_.\[\]]+)\s+(?<literal>""[^""\r\n]+""|[^\s#""]+)\s*(?:#.*)?$",
		RegexOptions.Compiled );

	private void ShowSamWithRelatedFiles( byte[] data, TreeNodeVM sourceNode )
	{
		ShowSamPreview( data, sourceNode.Name, sourceNode.Kind == NodeKind.File ? sourceNode.FullPath : null );
		var existingContent = PreviewArea.Content;
		// Detach before reparenting: keep the existing Tree/Text/Visual controls and handlers intact.
		PreviewArea.Content = null;
		var related = new StackPanel { Spacing = 6, Margin = new Thickness( 12, 8 ) };
		void AddText( string text ) => related.Children.Add( new TextBlock
		{
			Text = text, TextWrapping = TextWrapping.Wrap,
		} );
		AddText( "Related files" );
		AddText( $"Source: {GetNodeDisplayPath( sourceNode )}" );
		var text = Encoding.UTF8.GetString( data );
		var identity = Regex.Match( text, @"^\s*Info\.Id\s+(?<id>-?\d+)\b", RegexOptions.Multiline );
		if ( identity.Success )
			AddText( $"Source identifier: Info.Id = {identity.Groups["id"].Value} (not a filename)" );

		void AddLink( string evidence, TreeNodeVM target )
		{
			var button = new Button
			{
				Content = new TextBlock
				{
					Text = $"{evidence}\n→ {target.Name} — {GetNodeDisplayPath( target )}",
					TextWrapping = TextWrapping.Wrap,
				},
				HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
			};
			button.Click += async ( _, __ ) => await NavigateToNodeAsync( target );
			related.Children.Add( button );
		}

		try
		{
			var parent = sourceNode.Parent;
			if ( parent != null )
				EnsureChildrenLoaded( parent );
			var siblings = parent?.Children.Where( n => n.Kind is NodeKind.File or NodeKind.WadFile ).ToArray()
				?? Array.Empty<TreeNodeVM>();
			var explicitTargets = new HashSet<TreeNodeVM>();
			bool inBlock = false;
			foreach ( var line in text.Replace( "\r\n", "\n" ).Split( '\n' ) )
			{
				if ( line.Trim() == "---" ) { inBlock = !inBlock; continue; }
				if ( inBlock ) continue;
				var match = SamRelatedLiteral.Match( line );
				if ( !match.Success ) continue;
				var literal = match.Groups["literal"].Value;
				var filename = literal.Trim( '"' );
				var extension = Path.GetExtension( filename );
				if ( !new[] { ".md2", ".rse", ".hmp" }.Contains( extension, StringComparer.OrdinalIgnoreCase ) )
					continue;
				var evidence = $"Explicit SAM reference — {match.Groups["key"].Value} = {literal}";
				// Match the WHOLE literal against actual immediate siblings; never basename/global fallback.
				var matches = siblings.Where( n => string.Equals( n.Name, filename, StringComparison.OrdinalIgnoreCase ) ).ToArray();
				if ( matches.Length == 1 )
				{
					explicitTargets.Add( matches[0] );
					AddLink( evidence, matches[0] );
				}
				else
					AddText( $"{evidence}\nUnresolved: {(matches.Length > 1 ? "ambiguous case-insensitive siblings" : "no matching sibling in source package")}. No global search or inferred path." );
			}
			foreach ( var sibling in siblings.Where( n => !explicitTargets.Contains( n ) &&
				(Path.GetExtension( n.Name ).Equals( ".rse", StringComparison.OrdinalIgnoreCase ) ||
				 Path.GetExtension( n.Name ).Equals( ".hmp", StringComparison.OrdinalIgnoreCase )) ) )
				AddLink( "Same-package companion — not named by SAM", sibling );
			if ( parent == null )
				AddText( "No source parent available; related-file resolution is limited to actual source siblings." );
		}
		catch ( Exception ex )
		{
			AddText( $"Related files unavailable: {ex.Message}. Existing SAM preview retained." );
		}
		AddText( "Inspection/navigation only; no DLL or RSE execution and no claim of live activation." );
		var container = new Grid { RowDefinitions = new RowDefinitions( "Auto,*" ) };
		container.Children.Add( new ScrollViewer { Content = related, MaxHeight = 250 } );
		var preserved = new ContentControl { Content = existingContent };
		Grid.SetRow( preserved, 1 );
		container.Children.Add( preserved );
		PreviewArea.Content = container;
	}
}
