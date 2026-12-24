using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class LevelLoader
{
	private const string SpecialFootprintMeta = "special_footprint";
	private readonly List<(Node3D Root, GodotRideVM Vm)> _specials = new();

	// The fixed special rides and shops of a layout stand like any placed attraction: at the
	// height of their footprint, on a base shaped to the ground, and walled in until built.
	private void SettleSpecialRides()
	{
		_specials.Clear();
		foreach ( var (folder, holder) in new[] { ("rides", "rides"), ("shops", "shops") } )
			foreach ( var root in GetNodeOrNull( holder )?.GetChildren().OfType<Node3D>().ToArray() ?? [] )
				SettleSpecial( folder, root );
	}

	private void SettleSpecial( string folder, Node3D root )
	{
		string name = root.Name;
		var path = ResolveVfsPath( $"levels/{CurrentLevel}/{folder}/{name}/{name}.sam" );
		if ( !_fs.FileExists( path ) || SamLoader.LoadObject( path ) is not { IsSpecial: true } info || root.Position == Vector3.Zero )
			return;
		var shape = PlacementValidator.ParseShape( info.Shape );
		if ( shape.Count == 0 )
			return;

		// These models are centred on their origin, a tile corner of the layout. An odd number
		// of tiles then needs half a tile to sit on the grid: taken towards the tile the engine
		// offset names (not read from the exe).
		const float size = TileGrid.TileWorldSize;
		var (width, height) = PlacementValidator.GetShapeSize( info.Shape );
		root.Position += new Vector3( width % 2 * size / 2, 0, -(height % 2) * size / 2 );
		int row = Mathf.RoundToInt( -root.Position.Z / size - height / 2f ) + _bbMinTx;
		int column = Mathf.RoundToInt( root.Position.X / size - width / 2f ) + _bbMinTy;
		var cells = shape.Select( cell => new PlacementValidator.PlacedShapeCell(
			row + height - 1 - cell.Dy, column + cell.Dx, cell.Dx, cell.Dy, cell.Type ) ).ToList();

		root.Position = root.Position with { Y = FootprintHeight( cells, root.Position ) + PlacedObjectLiftY };
		ConformBaseToTerrain( root, cells, OpenFloorUnder( root, cells ) );
		var tiles = new Godot.Collections.Array<Vector2I>();
		foreach ( var cell in cells )
			tiles.Add( new Vector2I( cell.TileX, cell.TileY ) );
		root.SetMeta( SpecialFootprintMeta, tiles );

		if ( root.GetNodeOrNull<GodotRideVM>( $"{name}_rse" ) is { IsUnbuiltSpecial: true } vm )
		{
			WallIn( root, "Closed", tiles, standing: true );
			_specials.Add( (root, vm) );
		}
	}

	/// <summary>Whether a special ride stands on land that is still closed.</summary>
	internal bool OnClosedLand( Node3D root )
		=> root.HasMeta( SpecialFootprintMeta ) &&
		   root.GetMeta( SpecialFootprintMeta ).AsGodotArray<Vector2I>().Any( tile => ParkShadeAt( tile ) < 1f );

	// The wall comes down when the ride is built.
	private void LowerBuiltSpecials()
	{
		for ( int i = _specials.Count - 1; i >= 0; i-- )
		{
			var (root, vm) = _specials[i];
			if ( IsInstanceValid( root ) && IsInstanceValid( vm ) && vm.IsUnbuiltSpecial )
				continue;
			if ( IsInstanceValid( root ) )
				root.GetChildren().OfType<RideHoarding>().FirstOrDefault()?.Lower();
			_specials.RemoveAt( i );
		}
	}
}
