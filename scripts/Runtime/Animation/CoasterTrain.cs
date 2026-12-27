using Godot;
using OpenTP.Simulation.Visitors;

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
	private float[] _distances = [];
	internal System.Action<float, Vector3>? BendBody { get; set; }
	internal System.Func<float, Vector3, Basis?>? GuidedFrame { get; set; }
	private float _speed;
	private TrainRules _rules = null!;

	// Inc 0047e5c0 runs a whole-track analysis when the speed setting changes.
	// The award reads this result, independently of frame rate and passenger trips.
	private System.Collections.Generic.IReadOnlyList<System.Numerics.Vector3>? _samples;
	private CoasterSpeed.Rules? _recordRules;
	private int? _recordSetting;
	private float _recordSpeed;

	internal void SetRecordProfile( System.Collections.Generic.IReadOnlyList<System.Numerics.Vector3> samples,
		CoasterSpeed.Rules rules )
	{
		_samples = samples;
		_recordRules = rules;
		_recordSetting = null;
		RecordSpeed( 60 ); // 00476d1d
	}

	internal float RecordSpeed( int setting )
	{
		if ( _recordSetting != setting && _samples != null && _recordRules != null )
		{
			_recordSetting = setting;
			_recordSpeed = CoasterSpeed.Measure( _samples, _recordRules, setting );
			SetMeta( "track_speed", _recordSpeed );
		}
		return _recordSpeed;
	}

	private float _lap;
	private LevelLoader? _resumeOwner;

	internal sealed record Motion( float Lap, float Distance, float Speed, bool Running );
	internal Motion CaptureMotion() => new( _lap, Travelled, _speed, Running );
	internal void RestoreMotion( Motion motion, LevelLoader loader )
	{
		_resumeOwner = loader;
		(_lap, Travelled, _speed, Running) = (motion.Lap, motion.Distance, motion.Speed, motion.Running);
		Place();
	}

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
		var distances = new float[cars.Length];
		for ( int i = 0; i < cars.Length; i++ ) distances[i] = i * spacing;
		InitAtDistances( curve, cars, distances, up, rules );
	}

	internal void InitAtDistances( Curve3D curve, Node3D[] cars, float[] distances, System.Func<float, Vector3> up, TrainRules rules )
	{
		_up = up;
		_rules = rules;
		_speed = rules.MinSpeed;
		_curve = curve;
		_cars = cars;
		_distances = distances;
		Name = "train";
		foreach ( var car in cars )
			AddChild( car );
		Place();
	}

	public override void _Process( double delta )
	{
		if ( _resumeOwner?.HoldingRestoredFrame == true ) return;
		_resumeOwner = null;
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

	private Basis? FrameAt( float at, Vector3 position, float length, out Vector3 forward )
	{
		if ( GuidedFrame?.Invoke( at, position ) is { } guided )
		{
			forward = -guided.Z;
			return guided;
		}
		var ahead = _curve.SampleBaked( Mathf.PosMod( at + 1f, length ), true ) - position;
		forward = ahead.Normalized();
		return ahead.LengthSquared() < 0.0001f ? null : LevelLoader.Facing( forward, _up( at ) );
	}

#if DEBUG
	// Read-only probe of the same pose as Place on either side of a ring boundary.
	public Basis DebugFrameAt( float at )
		=> FrameAt( at, _curve.SampleBaked( at, true ), _curve.GetBakedLength(), out _ ) ?? default;
#endif

	private void Place()
	{
		float length = _curve.GetBakedLength();
		for ( int i = 0; i < _cars.Length; i++ )
		{
			float at = Mathf.PosMod( Travelled - _distances[i], length );
			var position = _curve.SampleBaked( at, true );
			if ( FrameAt( at, position, length, out var forward ) is not { } basis )
				continue;
			_cars[i].Transform = new Transform3D( basis, position );
			if ( i == 0 ) BendBody?.Invoke( at, forward );
		}
	}
}

/// <summary>The figures of sCoasterType that drive a train.</summary>
public sealed record TrainRules( float PerHeight, float Uphill, float Downhill, float MinSpeed, float MaxSpeedAtMinSetting,
	float MaxSpeedAtMaxSetting );
