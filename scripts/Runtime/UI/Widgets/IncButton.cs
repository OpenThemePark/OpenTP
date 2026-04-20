using Godot;

/// <summary>
/// Factory for standard TPI UI buttons using the b_ texture naming convention.
/// Textures resolved: b_{stem}.fsh (normal), b_{stem}h.fsh (hover + pressed), b_{stem}d.fsh (disabled).
/// All buttons play <see cref="UiSoundPlayer.UiSound.Button"/> on press by default.
/// </summary>
public static class IncButton
{
	/// <summary>
	/// Creates a TextureButton from the b_ button texture set.
	/// Pass a bare stem such as "okay", "minus", "close", "cancel", "options", "delete", "fire".
	/// </summary>
	public static TextureButton Create(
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
