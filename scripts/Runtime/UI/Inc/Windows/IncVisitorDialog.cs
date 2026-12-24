using Godot;
using OpenTP.Simulation.Visitors;
using System.Linq;

/// <summary>
/// List All Visitors and Visitor Statistics (UITEXT 365-385), read from the visitor simulation.
/// A visitor's status is the KIDSTATES line of their native state. Ride counts, time in the park,
/// thoughts and the happiness bands are not recorded.
/// </summary>
internal sealed partial class IncVisitorDialog : IncParkWindow
{
	private bool _statistics;
	private int? _selected;

	public void Open( bool statistics )
	{
		_statistics = statistics;
		_selected = null;
		Open();
	}

	protected override Vector2 WindowSize => new( _statistics ? 1100 : 1500, _statistics ? 750 : 900 );

	protected override string Caption => S( _statistics ? 376 : 838 );

	protected override string Explanation => _statistics
		? T( "Figures marked n/a are not recorded yet.", "Les chiffres marqués n/a ne sont pas encore comptabilisés." )
		: T( "Choose a visitor, then follow them in the park.", "Choisissez un visiteur, puis suivez-le dans le parc." );

	private NativeVisitor[] All => Level.Visitors?.All.ToArray() ?? System.Array.Empty<NativeVisitor>();

	private static string Kind( NativeVisitor visitor ) => S( 373 + System.Math.Clamp( visitor.Generation, 0, 2 ) );

	private static string Status( NativeVisitor visitor )
		=> UiText.Personnel( "KIDSTATES", (int)visitor.State ).TrimEnd( ':', ' ' );

	protected override void Fill( VBoxContainer content )
	{
		if ( _statistics )
			Statistics( content );
		else
			List( content );
	}

	private void Statistics( VBoxContainer content )
	{
		var grid = Figures( Screen( content ) );
		Figure( grid, S( 383 ), () => $"{All.Length}", 30 );
		Figure( grid, S( 377 ), () => All is { Length: > 0 } all ? $"{(int)all.Average( v => v.Happiness )} %" : "—", 30 );
		Figure( grid, S( 379 ), () => All is { Length: > 0 } all ? Money( (int)all.Average( v => v.Spent ) ) : "—", 30 );
		foreach ( int caption in new[] { 384, 378, 380, 381, 382, 385 } )
			Figure( grid, S( caption ), () => NotAvailable, 30 );
	}

	private void List( VBoxContainer content )
	{
		var columns = Row( 16 );
		columns.SizeFlagsVertical = SizeFlags.ExpandFill;
		content.AddChild( columns );

		var left = Column( 8 );
		left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		columns.AddChild( left );
		Table( left, "Visitors", new[] { (S( 366 ), 140), (S( 372 ), 180), (S( 371 ), 130), (S( 367 ), 130), (S( 206 ), 0) },
			() => All.Select( v => (v.Id, new[] { $"{v.Id}", Kind( v ), $"{(int)v.Happiness} %", Money( v.Cash ), Status( v ) }) ).ToList(),
			key => _selected = key );
		var total = Text( "", 24, Colors.White );
		left.AddChild( total );
		Live( () => total.Text = $"{S( 383 )} : {All.Length}" );

		var card = Screen( columns, expand: false, width: 430 );
		var name = Wrapped( "", 30, Colors.White );
		card.AddChild( name );
		NativeVisitor? Chosen() => All.FirstOrDefault( v => v.Id == _selected );
		var grid = Figures( card );
		Figure( grid, S( 372 ), () => Chosen() is { } v ? Kind( v ) : "—", 22 );
		Figure( grid, S( 371 ), () => Chosen() is { } v ? $"{(int)v.Happiness} %" : "—", 22 );
		Figure( grid, S( 199 ), () => Chosen() is { } v ? Money( v.Cash ) : "—", 22 );
		Figure( grid, S( 208 ), () => Chosen() is { } v ? Money( v.Spent ) : "—", 22 );
		foreach ( int caption in new[] { 200, 201, 202 } )
			Figure( grid, S( caption ), () => NotAvailable, 22 );
		var status = Wrapped( "", 22, Blue );
		card.AddChild( status );
		card.AddChild( new Control { SizeFlagsVertical = SizeFlags.ExpandFill } );
		var follow = IconButton( "Follow", "b_goto.MD2", "→", () =>
		{
			if ( _selected is not { } id || Level.Visitors?.GetNodeOrNull<Node3D>( $"visitor_{id}" ) is not { } body )
				return;
			var where = body.GlobalPosition;
			Close();
			LookAt( where );
		}, S( 610 ) );
		follow.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		card.AddChild( follow );
		Live( () =>
		{
			var v = Chosen();
			name.Text = v != null ? $"{S( 366 )} {v.Id}" : All.Length == 0 ? NotAvailable : S( 488 );
			status.Text = v != null ? Status( v ) : "";
			follow.Visible = v != null;
		} );
	}
}
