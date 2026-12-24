using Godot;

/// <summary>
/// Cars running along a coaster preview's curve. The speed is a stand-in for Coaster_SimTick
/// (Game.exe:004765e0): a steady pull, faster the further below the highest point.
/// </summary>
public sealed partial class CoasterTrain : Node3D
{
	private const float PullSpeed = 14f, Gravity = 30f;

	private Curve3D _curve = null!;
	private Node3D[] _cars = [];
	private float _spacing, _highest;

	/// <summary>Distance of the front car along the curve.</summary>
	public float Travelled { get; private set; }

	public void Init( Curve3D curve, Node3D[] cars, float spacing )
	{
		_curve = curve;
		_cars = cars;
		_spacing = spacing;
		Name = "train";
		foreach ( var point in curve.GetBakedPoints() )
			_highest = Mathf.Max( _highest, point.Y );
		foreach ( var car in cars )
			AddChild( car );
		Place();
	}

	public override void _Process( double delta )
	{
		float drop = Mathf.Max( 0, _highest - _curve.SampleBaked( Travelled ).Y );
		Travelled = Mathf.PosMod( Travelled + Mathf.Sqrt( PullSpeed * PullSpeed + Gravity * drop ) * (float)delta,
			_curve.GetBakedLength() );
		Place();
	}

	private void Place()
	{
		float length = _curve.GetBakedLength();
		for ( int i = 0; i < _cars.Length; i++ )
		{
			float at = Mathf.PosMod( Travelled - i * _spacing, length );
			var position = _curve.SampleBaked( at, true );
			var ahead = _curve.SampleBaked( Mathf.PosMod( at + 1f, length ), true ) - position;
			if ( ahead.LengthSquared() < 0.0001f )
				continue;
			var forward = ahead.Normalized();
			_cars[i].Transform = new Transform3D( Basis.LookingAt( forward,
				Mathf.Abs( forward.Y ) > 0.99f ? Vector3.Right : Vector3.Up ), position );
		}
	}
}
