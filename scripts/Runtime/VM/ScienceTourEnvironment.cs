using System;
using System.IO;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Runtime;

/// <summary>Science 1170. The host resolves the world position of (0x800,99)
/// in the station instance and owns the x87 provider and presentation handles.
/// Coordinates are in the original model frame, before the TOUR truncation.</summary>
public abstract class ScienceTourEnvironment : FlyingRideTerrainAngleEnvironment
{
	private readonly int _stationAsset;
	private readonly FlyingRideTourPosition _stationMarker;
	private readonly int _stationDegrees;
	public ScienceTourTerrain Terrain { get; }
	public sealed override FlyingRideNavigationMap Map => Terrain.Map;

	protected ScienceTourEnvironment( FlyingRideIslandTable table, FlyingRideMapRandomState random,
		FlyingRideAngleCore angle, TerrainHeightField ground, int stationAsset,
		FlyingRideTourPosition stationMarker, int stationDegrees )
		: this( table, random, angle, new ScienceTourTerrain( table, ground ), stationAsset, stationMarker, stationDegrees )
	{
	}

	private ScienceTourEnvironment( FlyingRideIslandTable table, FlyingRideMapRandomState random,
		FlyingRideAngleCore angle, ScienceTourTerrain terrain, int stationAsset,
		FlyingRideTourPosition stationMarker, int stationDegrees )
		: base( table, random, FlyingRideNumericAdmission.MaskedExceptionsPrecision53, angle, terrain, terrain )
	{
		if ( stationAsset <= 0 ) throw new ArgumentOutOfRangeException( nameof( stationAsset ) );
		if ( !float.IsFinite( stationMarker.X ) || !float.IsFinite( stationMarker.Y ) || !float.IsFinite( stationMarker.Z ) )
			throw new ArgumentOutOfRangeException( nameof( stationMarker ) );
		Terrain = terrain;
		_stationAsset = stationAsset;
		_stationMarker = stationMarker;
		_stationDegrees = stationDegrees;
	}

	// 006a948b..006a9548. Shipped Science tourride.MD2 has this marker
	// at part 5. Asset handles belong to the live park, never to PreBuilt.
	public sealed override int ResolveConstructionPart( int asset, int category, int ordinal )
		=> asset == _stationAsset && category == 0x800 && ordinal == 99 ? 5 : -1;

	public sealed override FlyingRideTourPosition ReadConstructionPosition( int asset, int part )
		=> asset == _stationAsset && part == 5 ? _stationMarker :
			throw new InvalidDataException( "Unbound Science station marker." );

	public sealed override int ReadConstructionAngle( int asset )
		=> asset == _stationAsset ? _stationDegrees : throw new InvalidDataException( "Unbound Science station angle." );

	public sealed override FlyingRideIslandState AllocateIslandImage() => new();
	public sealed override void FreeIslandImage( FlyingRideIslandState image ) { } // Registry releases the managed image.
}
