using Godot;
using System.Collections.Generic;

public partial class LevelLoader
{
	private ShaderMaterial? _flagMaterial;
	private double _flagTime;

	private void SpawnTerrainFlags( Dictionary<string, ImageTexture> textures )
	{
		if ( !textures.TryGetValue( "gte_lgo1", out var atlas ) )
			return;

		// Native cloth renderer 0x688170 uses a 6 x 4 grid inset from the pole.
		// Derive anchors from base.MD2 instead of duplicating the table at 0x9d6c84.
		QuadMesh? cloth = null;
		foreach ( var model in _terrainModels )
		for ( int i = 0; i < model.SourceMeshNames.Length; ++i )
		{
			string name = model.SourceMeshNames[i];
			if ( !name.StartsWith( "flag_pole", System.StringComparison.OrdinalIgnoreCase ) )
				continue;

			var anchor = TransformModelPoint( System.Numerics.Vector3.Zero, model.SourceMeshTransforms[i] ) + Vector3.Up;
			_flagMaterial ??= new ShaderMaterial {
				Shader = GD.Load<Shader>( "res://shaders/park_flag.gdshader" )
			};
			if ( cloth == null )
			{
				_flagMaterial.SetShaderParameter( "logo_atlas", atlas );
				cloth = new QuadMesh {
					Size = new Vector2( 9, 6 ), CenterOffset = new Vector3( 5, -3, 0 ),
					SubdivideWidth = 5, SubdivideDepth = 3, Material = _flagMaterial
				};
			}

			var flag = new MeshInstance3D {
				Name = "Cloth_" + name, Mesh = cloth, Position = anchor, ExtraCullMargin = 3,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
			};
			model.Instance.AddChild( flag );
			// The two rows of poles share the same two-logo atlas.
			flag.SetInstanceShaderParameter( "logo_row", anchor.Z < -45f ? 1f : 0f );
		}
	}

	private void AdvanceTerrainFlags( double delta )
	{
		if ( !EnableAnimations || _flagMaterial == null )
			return;

		_flagTime += delta * System.Math.Max( 0, AnimationSpeedMultiplier );
		_flagMaterial.SetShaderParameter( "wind_time", (float)_flagTime );
	}
}
