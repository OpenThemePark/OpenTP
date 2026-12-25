using Godot;

/// <summary>Runs a material's texture along, as a lift chain does.</summary>
public sealed partial class ScrollingTexture : Node
{
	private readonly StandardMaterial3D _material;
	private readonly float _rate;

	public ScrollingTexture( StandardMaterial3D material, float rate ) => (_material, _rate) = (material, rate);

	public override void _Process( double delta )
		=> _material.Uv1Offset = new Vector3( 0, Mathf.PosMod( _material.Uv1Offset.Y - _rate * (float)delta, 1 ), 0 );
}
