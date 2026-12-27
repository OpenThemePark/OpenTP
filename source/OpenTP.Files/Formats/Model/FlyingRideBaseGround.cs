namespace OpenTP;

/// <summary>
/// Inc 004a89c5 → 004a8430 → 0086fab0, only when 004a8760 found no HMP grid.
/// The caller supplies cell coordinates multiplied by ten. With the shipped
/// ten-unit pitch both interpolation fractions vanish, on either diagonal.
/// </summary>
public sealed class FlyingRideBaseGround
{
	private readonly TerrainHeightField _field;

	public FlyingRideBaseGround( TerrainHeightField field )
	{
		ArgumentNullException.ThrowIfNull( field );
		if ( field.ScaleX != 10 || field.ScaleZ != 10 )
			throw new NotSupportedException( "Flying ride corner sampling requires ten-unit terrain cells." );
		_field = field;
	}

	public int ReadFallbackHeightTruncated( float x, float z )
	{
		if ( !float.IsFinite( x ) || x % 10 != 0 ) throw new ArgumentOutOfRangeException( nameof( x ) );
		if ( !float.IsFinite( z ) || z % 10 != 0 ) throw new ArgumentOutOfRangeException( nameof( z ) );
		if ( x < 0 || z < 0 || x >= _field.Width * 10 || z >= _field.Depth * 10 ) return 0;
		return checked((int)_field.GetCornerHeight( (int)x / 10, (int)z / 10 ));
	}
}
