using Godot;
using OpenTP.Simulation.Visitors;
using System.Linq;

/// <summary>
/// List All Visitors, the visitor card and Visitor Statistics (UITEXT 199-207, 365-385), read
/// from the visitor simulation. The card holds what 00599400 builds and 00599b80 fills, a list
/// row what 0051ece0 gives: number, kind, satisfaction and current thought.
/// </summary>
internal sealed partial class IncVisitorDialog : IncParkWindow
{
	private enum View { List, Card, Statistics }

	private View _view;
	private int? _selected;

	public void Open( bool statistics )
	{
		_view = statistics ? View.Statistics : View.List;
		_selected = null;
		Open();
	}

	/// <summary>The card of one visitor, as a click on them in the park opens it.</summary>
	public void OpenFor( int visitor )
	{
		_view = View.Card;
		_selected = visitor;
		Open();
	}

	protected override Vector2 WindowSize => _view switch
	{
		View.Statistics => new( 1100, 750 ),
		View.Card => new( 900, 960 ),
		_ => new( 1600, 940 ),
	};

	protected override string Caption => S( _view switch { View.Statistics => 376, View.Card => 488, _ => 838 } );

	protected override string Explanation => _view switch
	{
		View.Statistics => T( "Figures marked n/a are not recorded yet.", "Les chiffres marqués n/a ne sont pas encore comptabilisés." ),
		View.Card => T( "What this visitor has done, feels and thinks.", "Ce que ce visiteur a fait, ressent et pense." ),
		_ => T( "Choose a visitor, then follow them in the park.", "Choisissez un visiteur, puis suivez-le dans le parc." ),
	};

	private NativeVisitor[] All => Level.Visitors?.All.ToArray() ?? System.Array.Empty<NativeVisitor>();

	private NativeVisitor? Chosen() => All.FirstOrDefault( v => v.Id == _selected );

	private static string Kind( NativeVisitor visitor ) => S( 373 + System.Math.Clamp( visitor.Generation, 0, 2 ) );

	private static string Thought( int thought )
		=> thought == 0 ? "—" : UiText.Personnel( "THOUGHTS", thought );

	// KIDSTATES by state; riding shows the attraction's name, a gesture the state around it.
	private string Status( NativeVisitor visitor )
	{
		var state = visitor.ShownState;
		return state == NativeVisitorState.Riding && Level.Visitors?.AttractionName( visitor.RideId ) is { } name
			? name : UiText.Personnel( "KIDSTATES", (int)state ).TrimEnd( ':', ' ' );
	}

	protected override void Fill( VBoxContainer content )
	{
		if ( _view == View.Statistics )
			Statistics( content );
		else if ( _view == View.Card )
			Card( Screen( content ) );
		else
			List( content );
	}

	private void Statistics( VBoxContainer content )
	{
		var grid = Figures( Screen( content ) );
		string Average( System.Func<NativeVisitor, double> of, string format )
			=> All is { Length: > 0 } all ? string.Format( format, all.Average( of ) ) : "—";
		Figure( grid, S( 383 ), () => $"{All.Length}", 30 );
		Figure( grid, S( 377 ), () => Average( v => (int)v.Happiness, "{0:0} %" ), 30 );
		Figure( grid, S( 378 ), () => Average( v => v.Purchases, "{0:0.0}" ), 30 );
		Figure( grid, S( 379 ), () => All is { Length: > 0 } all ? Money( (int)all.Average( v => v.Spent ) ) : "—", 30 );
		Figure( grid, S( 380 ), () => Average( v => v.RidesTried, "{0:0.0}" ), 30 );
		Figure( grid, S( 381 ), () => Average( v => v.SideshowsTried, "{0:0.0}" ), 30 );
		Figure( grid, S( 382 ), () => Thought( All.Where( v => v.Thought != 0 ).GroupBy( v => v.Thought )
			.OrderByDescending( group => group.Count() ).Select( group => group.Key ).FirstOrDefault() ), 30 );
		foreach ( int caption in new[] { 384, 385 } )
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
		Table( left, "Visitors", new[] { (S( 366 ), 140), (S( 372 ), 150), (S( 371 ), 150), (S( 370 ), 0) },
			() => All.Select( v => (v.Id, new[] { $"{v.Number}", Kind( v ), $"{(int)v.Happiness} %", Thought( v.Thought ) }) ).ToList(),
			key => _selected = key );
		var total = Text( "", 24, Colors.White );
		left.AddChild( total );
		Live( () => total.Text = $"{S( 383 )} : {All.Length}" );

		Card( Screen( columns, expand: false, width: 620 ) );
	}

	private void Card( VBoxContainer card )
	{
		var name = Wrapped( "", 30, Colors.White );
		card.AddChild( name );

		var bubble = Row( 16 );
		var picture = new TextureRect { CustomMinimumSize = new Vector2( 96, 93 ), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest };
		bubble.AddChild( picture );
		var thought = Wrapped( "", 26, Yellow );
		thought.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		bubble.AddChild( thought );
		card.AddChild( bubble );

		var grid = Figures( card );
		Figure( grid, S( 372 ), () => Chosen() is { } v ? Kind( v ) : "—", 22 );
		Figure( grid, S( 201 ), () => Chosen() is { } v ? $"{v.RidesTried}" : "—", 22 );
		Figure( grid, S( 202 ), () => Chosen() is { } v ? $"{v.SideshowsTried}" : "—", 22 );
		Figure( grid, S( 203 ), () => Chosen() is { } v ? $"{v.PrizesWon}" : "—", 22 );
		Figure( grid, S( 204 ), () => Chosen() is { } v ? $"{v.Purchases}" : "—", 22 );

		Bar( card, "Satisfaction", S( 205 ), () => Chosen()?.Happiness );
		Bar( card, "Excitement", S( 207 ), () => Chosen()?.PreferredExcitement );

		card.AddChild( Text( S( 206 ), 22, Colors.White ) );
		var status = Wrapped( "", 24, Blue );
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
			name.Text = v != null ? $"{S( 366 )} {v.Number}" : All.Length == 0 || _view == View.Card ? NotAvailable : S( 488 );
			picture.Texture = v != null ? Level.Visitors?.ThoughtPicture( v.Thought ) : null;
			thought.Text = v != null ? Thought( v.Thought ) : "";
			status.Text = v != null ? Status( v ) : "";
			follow.Visible = v != null;
		} );
	}

	// The original draws these with happygrad.tga and ridestatbar.tga; a plain bar stands in.
	private void Bar( VBoxContainer card, string node, string caption, System.Func<float?> value )
	{
		card.AddChild( Text( caption, 22, Colors.White ) );
		var bar = new ProgressBar { Name = node, MaxValue = 100, CustomMinimumSize = new Vector2( 0, 34 ) };
		card.AddChild( bar );
		Live( () => bar.Value = value() ?? 0 );
	}
}
