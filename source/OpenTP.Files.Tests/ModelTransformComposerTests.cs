namespace OpenTP.Files.Tests;

public sealed class ModelTransformComposerTests
{
	[Fact]
	public void Helper_dummy_translation_does_not_push_arabian_instal2_snake_out_of_scene()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string modelPath = Path.Combine( root, "extracted", "Data", "levels", "arabian", "features", "instal2", "instal2.MD2" );

		Assert.True( File.Exists( modelPath ), $"Missing test asset: {modelPath}" );

		var model = new OpenTP.ModelFile( modelPath );
		int jarIndex = model.Meshes.FindIndex( mesh => NormalizeMeshName( mesh.Name ).Contains( "jar", StringComparison.OrdinalIgnoreCase ) );
		int snakeIndex = model.Meshes.FindIndex( mesh => NormalizeMeshName( mesh.Name ).Contains( "snake", StringComparison.OrdinalIgnoreCase ) );

		Assert.True( jarIndex >= 0, "Expected a visible 'jar' mesh." );
		Assert.True( snakeIndex >= 0, "Expected a visible 'snake' mesh." );
		var snakeLocalTranslation = new System.Numerics.Vector3(
			model.Meshes[snakeIndex].TransformMatrix.M41,
			model.Meshes[snakeIndex].TransformMatrix.M42,
			model.Meshes[snakeIndex].TransformMatrix.M43 );
		Assert.InRange( snakeLocalTranslation.Length(), 0f, 128f );

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms,
			parentIndices,
			inheritParentBasis,
			meshes: model.Meshes );

		var jarTranslation = new System.Numerics.Vector3(
			worldTransforms[jarIndex].M41,
			worldTransforms[jarIndex].M42,
			worldTransforms[jarIndex].M43 );
		var snakeTranslation = new System.Numerics.Vector3(
			worldTransforms[snakeIndex].M41,
			worldTransforms[snakeIndex].M42,
			worldTransforms[snakeIndex].M43 );

		Assert.InRange( ( snakeTranslation - jarTranslation ).Length(), 0f, 128f );
	}

	[Fact]
	public void Science_bus_wheels_inherit_rotated_bus_body_basis()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string modelPath = Path.Combine( root, "extracted", "Data", "levels", "science", "features", "bus", "bus.MD2" );

		Assert.True( File.Exists( modelPath ), $"Missing test asset: {modelPath}" );

		var model = new OpenTP.ModelFile( modelPath );
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );

		int wheelCount = 0;
		for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
		{
			string meshName = NormalizeMeshName( model.Meshes[meshIndex].Name );
			if ( !meshName.Contains( "wheel", StringComparison.OrdinalIgnoreCase ) )
				continue;

			wheelCount++;
			Assert.True( inheritParentBasis[meshIndex], $"Expected '{meshName}' to inherit its rotated parent basis." );
		}

		Assert.True( wheelCount >= 4, "Expected at least four wheel meshes in science bus." );
	}

	private static string NormalizeMeshName( string? name )
		=> (name ?? string.Empty).TrimEnd( '\0' ).Trim();
}
