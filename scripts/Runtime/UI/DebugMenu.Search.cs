using Godot;
using System;
using System.Collections.Generic;

// One field above the tabs finds any button, choice or list entry of the whole menu.
public partial class DebugMenu
{
	private const int SearchLimit = 200;
	private readonly List<(Node Target, int Index)> _searchHits = new();

	private void BuildSearch( TabContainer tabs )
	{
		var field = new LineEdit { Name = "DebugSearch", PlaceholderText = "Rechercher partout…", ClearButtonEnabled = true };
		var results = new ItemList { Name = "DebugSearchResults", Visible = false,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill };
		var parent = tabs.GetParent();
		parent.AddChild( field );
		parent.MoveChild( field, tabs.GetIndex() );
		parent.AddChild( results );
		parent.MoveChild( results, tabs.GetIndex() );

		field.TextChanged += text =>
		{
			results.Clear();
			_searchHits.Clear();
			// Most lists are only filled when their tab is shown.
			if ( !results.Visible && text.Trim().Length > 1 )
			{
				RefreshAll();
				RefreshAttractions();
			}
			results.Visible = text.Trim().Length > 1;
			tabs.Visible = !results.Visible;
			if ( results.Visible )
				Search( tabs, "", text.Trim(), results );
		};
		results.ItemSelected += index =>
		{
			var (target, entry) = _searchHits[(int)index];
			field.Text = "";
			results.Visible = false;
			tabs.Visible = true;
			Reveal( target, entry );
		};
	}

	private void Search( Node node, string path, string wanted, ItemList results )
	{
		void Offer( string text, int entry )
		{
			if ( _searchHits.Count >= SearchLimit || !text.Contains( wanted, StringComparison.OrdinalIgnoreCase ) )
				return;
			_searchHits.Add( (node, entry) );
			results.AddItem( $"{path}  {text.Replace( '\n', ' ' )}" );
		}

		if ( node.GetParent() is TabContainer )
		{
			Offer( node.Name, -1 );
			path = path.Length == 0 ? $"{node.Name} ›" : $"{path} {node.Name} ›";
		}
		switch ( node )
		{
			case OptionButton option:
				for ( int i = 0; i < option.ItemCount; i++ ) Offer( option.GetItemText( i ), i );
				break;
			case Button button: Offer( button.Text, -1 ); break;
			case Label label: Offer( label.Text, -1 ); break;
			case ItemList list:
				for ( int i = 0; i < list.ItemCount; i++ ) Offer( list.GetItemText( i ), i );
				break;
			case Tree tree:
				int row = 0;
				for ( var item = tree.GetRoot(); item != null; item = item.GetNextInTree(), row++ )
					Offer( item.GetText( 0 ), row );
				break;
		}
		foreach ( var child in node.GetChildren() )
			Search( child, path, wanted, results );
	}

	// Opens the tabs down to the entry and selects it; nothing is pressed.
	private static void Reveal( Node target, int entry )
	{
		if ( !IsInstanceValid( target ) )
			return;
		for ( var node = target; node.GetParent() is { } parent; node = parent )
			if ( parent is TabContainer container && node is Control page )
				container.CurrentTab = container.GetTabIdxFromControl( page );
		switch ( target )
		{
			case OptionButton option:
				option.Select( entry );
				option.EmitSignal( OptionButton.SignalName.ItemSelected, entry );
				break;
			case ItemList list:
				list.Select( entry );
				list.EnsureCurrentIsVisible();
				list.EmitSignal( ItemList.SignalName.ItemSelected, entry );
				break;
			case Tree tree:
				var item = tree.GetRoot();
				for ( int i = 0; i < entry && item != null; i++ ) item = item.GetNextInTree();
				if ( item == null ) break;
				item.UncollapseTree();
				tree.SetSelected( item, 0 );
				tree.ScrollToItem( item );
				break;
		}
		if ( target is Control control )
			Callable.From( () =>
			{
				for ( var up = control.GetParent(); up != null; up = up.GetParent() )
					if ( up is ScrollContainer scroll ) scroll.EnsureControlVisible( control );
				if ( control.FocusMode != Control.FocusModeEnum.None ) control.GrabFocus();
			} ).CallDeferred();
	}
}
