using Godot;

/// <summary>
/// Cars running along a coaster's curve. The speed follows the game's rule (the type's
/// fAccelerationPerHeight times the height lost or won, between fMinSpeed and the speed
/// setting's limit), taken as units a second.
/// </summary>
public sealed partial class CoasterTrain : Node3D
{

	private Curve3D _curve = null!;
	private Node3D[] _cars = [];
	private System.Func<float, Vector3> _up = _ => Vector3.Up;
	private float _spacing, _speed;
	private TrainRules _rules = null!;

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

	public void Init( Curve3D curve, Node3D[] cars, float spacing, System.Func<float, Vector3> up, TrainRules rules )
	{
		_up = up;
		_rules = rules;
		_speed = rules.MinSpeed;
		_curve = curve;
		_cars = cars;
		_spacing = spacing;
		Name = "train";
		foreach ( var car in cars )
			AddChild( car );
		Place();
	}

	public override void _Process( double delta )
	{
		if ( !Looping && !Running )
			return;
		float step = _speed * (float)delta;
		float before = _curve.SampleBaked( Travelled ).Y;
		Travelled = Mathf.PosMod( Travelled + step, _curve.GetBakedLength() );
		float drop = before - _curve.SampleBaked( Travelled ).Y;
		// The ride's speed setting is halfway until it reaches the train.
		float limit = (_rules.MaxSpeedAtMinSetting + _rules.MaxSpeedAtMaxSetting) / 2;
		_speed = Mathf.Clamp( _speed + _rules.PerHeight * drop * (drop < 0 ? _rules.Uphill : _rules.Downhill),
			_rules.MinSpeed, Mathf.Max( _rules.MinSpeed, limit ) );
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

/// <summary>The figures of sCoasterType that drive a train.</summary>
public sealed record TrainRules( float PerHeight, float Uphill, float Downhill, float MinSpeed, float MaxSpeedAtMinSetting,
	float MaxSpeedAtMaxSetting );
