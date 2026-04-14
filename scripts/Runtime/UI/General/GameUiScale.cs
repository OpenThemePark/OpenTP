using Godot;

public readonly struct GameUiScale
{
	private readonly float _value;

	public GameUiScale( float value )
	{
		_value = Mathf.Clamp( value, 1.0f, 3.0f );
	}

	public float Value => _value;
	public float F( float value ) => value * _value;
	public int I( int value ) => Mathf.RoundToInt( value * _value );
	public Vector2 V( float x, float y ) => new( F( x ), F( y ) );
}
