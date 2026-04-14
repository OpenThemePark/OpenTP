using Godot;

public static class GameUiTextures
{
	public static ImageTexture? Load( string fileNameOrStem )
		=> LoadCore( fileNameOrStem, required: true );

	public static ImageTexture? LoadOptional( string fileNameOrStem )
		=> LoadCore( fileNameOrStem, required: false );

	private static ImageTexture? LoadCore( string fileNameOrStem, bool required )
	{
		var fileName = fileNameOrStem.EndsWith( ".fsh", System.StringComparison.OrdinalIgnoreCase )
			? fileNameOrStem
			: $"{fileNameOrStem}.fsh";
		var vfsPath = $"ui.wad/textures/{fileName}";
		if ( !required )
		{
			try
			{
				if ( !TpiLoader.TextureExists( vfsPath ) )
					return null;
			}
			catch
			{
				return null;
			}
		}

		var texture = TpiLoader.LoadTexture( vfsPath );
		if ( texture == null && required )
			GD.PrintErr( $"[GameUi] Missing UI texture ui.wad/textures/{fileName}" );
		return texture;
	}

	public static TextureButton CreateTextureButton(
		string stem,
		Vector2 size,
		string tooltip = "",
		bool toggle = false )
	{
		var button = new TextureButton
		{
			TextureNormal = Load( stem ),
			TextureHover = LoadOptional( $"{stem}h" ) ?? Load( stem ),
			TexturePressed = LoadOptional( $"{stem}h" ) ?? Load( stem ),
			TextureDisabled = LoadOptional( $"{stem}d" ) ?? Load( stem ),
			IgnoreTextureSize = true,
			StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
			CustomMinimumSize = size,
			ToggleMode = toggle,
			TooltipText = tooltip,
		};

		return button;
	}
}
