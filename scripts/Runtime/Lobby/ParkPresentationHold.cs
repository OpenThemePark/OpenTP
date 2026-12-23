using Godot;
using System.Collections.Generic;

/// <summary>
/// Puts the park HUD, its input and the park camera aside while another screen owns the view.
/// </summary>
public sealed class ParkPresentationHold
{
	private Node? _hud;
	private ParkCamera? _camera;
	private readonly List<CanvasLayer> _hidden = new();

	/// <summary>Safe to call every frame: the HUD is built after the first level load.</summary>
	public void Apply( Node scene )
	{
		if ( _camera == null && scene.GetNodeOrNull<ParkCamera>( "Camera" ) is { } camera )
		{
			_camera = camera;
			_camera.ProcessMode = Node.ProcessModeEnum.Disabled;
		}
		if ( _hud != null || scene.GetNodeOrNull( "GameUiRoot" ) is not { } hud )
			return;
		_hud = hud;
		_hud.ProcessMode = Node.ProcessModeEnum.Disabled;
		foreach ( var node in _hud.FindChildren( "*", nameof( CanvasLayer ), true, false ) )
			if ( node is CanvasLayer { Visible: true } layer )
			{
				layer.Visible = false;
				_hidden.Add( layer );
			}
	}

	public void Release()
	{
		if ( _hud != null && GodotObject.IsInstanceValid( _hud ) )
			_hud.ProcessMode = Node.ProcessModeEnum.Always;
		foreach ( var layer in _hidden )
			if ( GodotObject.IsInstanceValid( layer ) ) layer.Visible = true;
		if ( _camera != null && GodotObject.IsInstanceValid( _camera ) )
		{
			_camera.ProcessMode = Node.ProcessModeEnum.Inherit;
			_camera.Current = true;
		}
		_hud = null;
		_camera = null;
		_hidden.Clear();
	}
}
