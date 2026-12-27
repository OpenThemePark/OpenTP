using Godot;

// Loading is synchronous. Draw directly so progress is visible before the next game tick.
internal sealed class LoadingScreen : System.IDisposable
{
	private readonly Rid _canvas;
	private readonly Rid _item;
	private readonly Viewport _viewport;
	private readonly bool _was3DDisabled;
	private ulong _lastDraw;

	public LoadingScreen( Viewport viewport )
	{
		_viewport = viewport;
		if ( DisplayServer.GetName() == "headless" )
			return;

		_was3DDisabled = viewport.Disable3D;
		viewport.Disable3D = true;
		_canvas = RenderingServer.CanvasCreate();
		_item = RenderingServer.CanvasItemCreate();
		RenderingServer.ViewportAttachCanvas( viewport.GetViewportRid(), _canvas );
		RenderingServer.ViewportSetCanvasStacking( viewport.GetViewportRid(), _canvas, 120, 0 );
		RenderingServer.CanvasItemSetParent( _item, _canvas );
		Draw( 0 );
	}

	public void Draw( int percent )
	{
		if ( !_item.IsValid )
			return;
		ulong now = Time.GetTicksMsec();
		if ( percent is > 0 and < 100 && now - _lastDraw < 50 )
			return;
		_lastDraw = now;

		var size = _viewport.GetVisibleRect().Size;
		float width = Mathf.Min( 480, size.X * 0.6f );
		var origin = (size * 0.5f + new Vector2( -width / 2, 20 )).Round();
		RenderingServer.CanvasItemClear( _item );
		RenderingServer.CanvasItemAddRect( _item, new Rect2( Vector2.Zero, size ), UiTheme.Color( "loading/rect2" ) );
		ThemeDB.FallbackFont.DrawString( _item, origin - new Vector2( 0, 25 ), "Loading",
			HorizontalAlignment.Center, width, 36, Colors.White );
		RenderingServer.CanvasItemAddRect( _item, new Rect2( origin, new Vector2( width, 12 ) ), UiTheme.Color( "loading/vector2" ) );
		RenderingServer.CanvasItemAddRect( _item, new Rect2( origin, new Vector2( width * percent / 100f, 12 ) ), UiTheme.Color( "loading/vector2_2" ) );
		RenderingServer.ForceDraw();
	}

	public void Dispose()
	{
		if ( !_item.IsValid )
			return;
		RenderingServer.FreeRid( _item );
		RenderingServer.FreeRid( _canvas );
		_viewport.Disable3D = _was3DDisabled;
	}
}
