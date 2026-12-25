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
	private System.Func<float, Vector3> _up = _ => Vector3.Up;
	private float _spacing, _highest;

	private float _lap;

	/// <summary>A preview goes round for ever; a ride's train waits at its station.</summary>
	public bool Looping { get; private set; } = true;

	public bool Running { get; private set; }

	private float _station;

	/// <summary>Stops the train at the point of the loop nearest its station.</summary>
	public void Park( Vector3 station )
	{
		(Looping, Running) = (false, false);
		Travelled = _station = _curve.GetClosestOffset( station );
		Place();
	}

	/// <summary>One lap from the station.</summary>
	public void Launch()
	{
		_lap = 0;
		Running = true;
	}

	/// <summary>Distance of the front car along the curve.</summary>
	public float Travelled { get; private set; }

	public void Init( Curve3D curve, Node3D[] cars, float spacing, System.Func<float, Vector3> up )
	{
		_up = up;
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
		if ( !Looping && !Running )
			return;
		float drop = Mathf.Max( 0, _highest - _curve.SampleBaked( Travelled ).Y );
		float step = Mathf.Sqrt( PullSpeed * PullSpeed + Gravity * drop ) * (float)delta;
		Travelled = Mathf.PosMod( Travelled + step, _curve.GetBakedLength() );
		_lap += step;
		if ( Running && _lap >= _curve.GetBakedLength() )
		{
			Running = false;
			Travelled = _station;
		}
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
			_cars[i].Transform = new Transform3D( LevelLoader.Facing( forward, _up( at ) ), position );
		}
	}
}
