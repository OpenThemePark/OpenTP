using Godot;

public partial class LevelLoader
{
	private ParkWeather? _weather;

	/// <summary>The park's weather; the level owns it and takes it down on reload.</summary>
	public ParkWeather Weather
	{
		get
		{
			if ( _weather == null || !GodotObject.IsInstanceValid( _weather ) )
				AddChild( _weather = new ParkWeather( this ) );
			return _weather;
		}
	}

	/// <summary>Changes the weather of the current park; the lobby has its own.</summary>
	public void SetWeather( ParkWeather.Kind kind, Camera3D camera )
	{
		if ( CurrentLevel is not ("lobby" or "menu") )
			Weather.Set( kind, camera );
	}
}
