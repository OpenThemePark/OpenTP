using OpenTP.Simulation.Staff;

namespace OpenTP.Simulation.Visitors;

public sealed partial class NativeVisitors
{
	/// <summary>Inc statistics +1ch. Removing a shop or losing a customer does not undo a sale.</summary>
	public int CostumesIssued { get; private set; }

	// 00612e89, 00612f4e. Each Inc park has one costume variant.
	// 006902f0 still draws for the sheet, before the two goods draws.
	private void SettleCostume( NativeVisitor person )
	{
		if ( !person.WearingCostume )
		{
			person.WearingCostume = true;
			_random.Next();
			person.SpriteVariant = 0;
			CostumesIssued++;
			_random.Next();
			_random.Next();
			return;
		}

		// 00613061..006130ad. A second purchase changes back to the kids
		// group and reseeds the shared ParkMap cell with the 16-bit guest ID.
		person.WearingCostume = false;
		var seed = (uint)(person.Id & 0xffff);
		if ( _random is ParkMapRandom map ) map.Cell.Seed( seed );
		else _random = new ParkMapRandom( seed );
		person.SpriteVariant = (int)((_random.Next() >> 2) % (uint)Math.Max( 1, _spriteVariants[0] ));
	}

	// 005c502a. Both 005b0210(0) and 005b2710 use 0060be00, including
	// riders on an eligible tile. Only the numerator checks sprite group 6.
	public int CostumePercent()
	{
		int total = 0, wearing = 0;
		foreach ( var visitor in All )
		{
			var cell = Cell( visitor );
			if ( _map.TileAt( cell.X, cell.Y ).Type is not (0 or 1 or 3 or 9 or 10) ) continue;
			total++;
			if ( visitor.WearingCostume ) wearing++;
		}
		return total == 0 ? 0 : wearing * 100 / total;
	}
}
