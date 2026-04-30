using Godot;

/// <summary>
/// Factory for standard TPI UI buttons.
/// Preferred: <see cref="Create"/> renders via the original MD2 mesh + 6-state material system.
/// Legacy: <see cref="CreateFsh"/> uses flat 2D FSH textures (faster, no SubViewport).
/// </summary>
public static class IncButton
{
	/// <summary>
	/// Creates an <see cref="IncMd2Button"/> from the b_{stem}.MD2 file.
	/// This renders the button using the original TPI 3-D quad mesh with correct state switching
	/// (normal / hover / pressed / disabled) without moving the display position.
	/// Pass a bare stem such as "okay", "close", "cancel", "help", "options".
	/// </summary>
	public static IncMd2Button Create(
		LevelLoader loader,
		string stem,
		Vector2 size,
		string tooltip = "",
		bool toggle = false,
		UiSoundPlayer.UiSound sound = UiSoundPlayer.UiSound.Button )
		=> IncMd2Button.Create( loader, stem, size, tooltip, toggle, sound );

	/// <summary>
	/// Creates a flat 2-D TextureButton using FSH textures (b_{stem}.fsh family).
	/// Use this when no <see cref="LevelLoader"/> is available or SubViewport overhead is undesirable.
	/// </summary>
	public static TextureButton CreateFsh(
		string stem,
		Vector2 size,
		string tooltip = "",
		bool toggle = false,
		UiSoundPlayer.UiSound sound = UiSoundPlayer.UiSound.Button )
	{
		var button = GameUiTextures.CreateTextureButton( $"b_{stem}", size, tooltip, toggle );
		button.Pressed += () => UiSoundPlayer.Play( sound );
		return button;
	}
}
