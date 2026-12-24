using Godot;

public partial class LevelLoader
{
	/// <summary>
	/// The render layer the park's cameras leave out. Surface shaders shade locked land only for
	/// such a camera: the model views of the interface share the shaders, not the park.
	/// </summary>
	internal const uint ParkViewLayer = 1u << 19;

	private static ImageTexture? _parkShade;
	private Image? _parkShadeImage;

	/// <summary>The light of a map tile: below 1 on land that is closed or not bought.</summary>
	public float ParkShadeAt( Vector2I tile )
		=> _terrainBrightnessByMapCoord.TryGetValue( tile, out float light ) ? light : _terrainGlobalBrightnessFactor;

	/// <summary>The map tile at the park's world origin.</summary>
	public Vector2I ParkShadeOrigin => new( _bbMinTx, _bbMinTy );

	// One texel per map tile, read by the surface shaders at each pixel's own place, so ground,
	// water, obstacles and rides are shaded alike.
	private void UpdateParkShade()
	{
		_parkShadeImage ??= Image.CreateEmpty( TileGrid.Width, TileGrid.Height, false, Image.Format.Rh );
		_parkShadeImage.Fill( new Color( _terrainGlobalBrightnessFactor, 0f, 0f ) );
		foreach ( var (tile, light) in _terrainBrightnessByMapCoord )
			if ( tile.X >= 0 && tile.X < TileGrid.Width && tile.Y >= 0 && tile.Y < TileGrid.Height )
				_parkShadeImage.SetPixel( tile.X, tile.Y, new Color( light, 0f, 0f ) );

		if ( _parkShade == null )
		{
			_parkShade = ImageTexture.CreateFromImage( _parkShadeImage );
			RenderingServer.GlobalShaderParameterSet( "park_shade", _parkShade );
		}
		else
			_parkShade.Update( _parkShadeImage );
		RenderingServer.GlobalShaderParameterSet( "park_shade_origin", new Vector2( _bbMinTx, _bbMinTy ) );
	}
}
