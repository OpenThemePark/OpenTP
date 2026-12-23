using Godot;

public partial class DebugMenu
{
	private void BuildAdvisorTab()
	{
		var list = new ItemList { Name = "Advisor", AllowReselect = true };
		_tabs.AddChild( list );
		_tabs.TabChanged += index =>
		{
			if ( index != list.GetIndex() || list.ItemCount != 0 ) return;
			foreach ( int id in _loader.AdvisorSpeechIds() )
			{
				int row = list.AddItem( $"SP_{id:D4}" );
				list.SetItemMetadata( row, id );
			}
		};
		list.ItemClicked += (row, _, button) =>
		{
			if ( button != (long)MouseButton.Left ) return;
			string result = _loader.CallAdvisor( list.GetItemMetadata( (int)row ).AsInt32() );
			list.SetItemTooltip( (int)row, result );
		};
	}
}
