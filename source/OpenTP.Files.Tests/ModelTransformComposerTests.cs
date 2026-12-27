namespace OpenTP.Files.Tests;

public sealed class ModelTransformComposerTests
{
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void Science_bridge_stays_in_its_authored_14_by_8_tile_footprint( bool renameMeshes )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		using var wad = new OpenTP.WadArchive( Path.Combine( root, "OGData/Data/levels/science/obstacles/Bridge.wad" ) );
		var model = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "bridge.MD2" ).GetData() ) );
		int center = model.Meshes.FindIndex( mesh => NormalizeMeshName( mesh.Name ) == "bb02" );
		Assert.True( center >= 0 );
		// Keep the base category, remove every asset-specific identifier.
		if ( renameMeshes )
			for ( int i = 0; i < model.Meshes.Count; i++ )
				model.Meshes[i].Name = i == 0 ? "base" : $"part{i}";
		var parents = model.Meshes.Select( m => m.ParentIndex ).ToArray();
		var local = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var world = ModelTransformComposer.ComposeMeshTransforms( local, parents, meshes: model.Meshes );
		// bridge.sam ShapeOffset (59,17), center of the two crossing rows.
		Assert.InRange( world[center].M41, 659f, 661f );
		Assert.InRange( world[center].M43, 209f, 211f );
	}

	// The native walker composes the authored node matrices as they are (004dbfc0,
	// 00499ab0). Each of these had a mesh laid flat or buried by a basis clean-up.
	[Theory]
	[InlineData( "science/rides/clock.wad", "clock.MD2" )]
	[InlineData( "science/rides/wilbur.wad", "car.MD2" )]
	[InlineData( "arabian/rides/kingtut.wad", "loopyl.MD2" )]
	[InlineData( "arabian/rides/tvsim.wad", "tvsim.MD2" )]
	[InlineData( "water/rides/bumpers.wad", "skatered.MD2" )]
	[InlineData( "jungle/terrain.wad", "base.MD2" )]
	public void Static_models_keep_their_authored_bases( string wadName, string modelName )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		using var wad = new OpenTP.WadArchive( Path.Combine( root, "OGData/Data/levels", wadName ) );
		var model = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( modelName ).GetData() ) );
		var local = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );

		for ( int i = 0; i < local.Length; i++ )
		{
			var authored = model.Meshes[i].TransformMatrix;
			// Footprint recentring may move a mesh; it never turns it.
			authored.Translation = local[i].Translation;
			AssertMatrixApproximatelyEqual( authored, local[i] );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void Arabian_instal2_snake_inherits_the_authored_helper_above_the_jar( bool renameMeshes )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		using var wad = new OpenTP.WadArchive( Path.Combine( root, "OGData/Data/levels/arabian/features/instal2.wad" ) );
		var model = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "instal2.MD2" ).GetData() ) );
		int jar = model.Meshes.FindIndex( mesh => mesh.Name.Contains( "jar", StringComparison.OrdinalIgnoreCase ) );
		int snake = model.Meshes.FindIndex( mesh => mesh.Name.Contains( "snake", StringComparison.OrdinalIgnoreCase ) );
		Assert.True( jar >= 0 && snake >= 0 );
		Assert.Equal( jar, model.Meshes[snake].ParentIndex );
		if ( renameMeshes )
			for ( int i = 0; i < model.Meshes.Count; i++ )
				model.Meshes[i].Name = $"part{i}";

		var local = ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parents = model.Meshes.Select( m => m.ParentIndex ).ToArray();
		var world = ModelTransformComposer.ComposeMeshTransforms( local, parents, meshes: model.Meshes );

		// Native row-vector product of MD2 nodes 0x32cc, 0x341c and 0x322c.
		// The jar's vertices are already offset from its pivot. Comparing the
		// two pivots alone would incorrectly reject the authored placement.
		var origin = world[snake].Translation;
		Assert.InRange( origin.X, 688.72f, 688.73f );
		Assert.InRange( origin.Y, 32.85f, 32.86f );
		Assert.InRange( origin.Z, 108.17f, 108.18f );
	}

	[Fact]
	public void Arabian_instal2_uses_the_scale_keys_of_its_animated_helper()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		using var wad = new OpenTP.WadArchive( Path.Combine( root, "OGData/Data/levels/arabian/features/instal2.wad" ) );
		var clip = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "instal2m.MD2" ).GetData() ) ).CompactAnimation!;
		var helper = clip.TransformPlayback!.Tracks.Single( t => t.SourceTargetMeshIndex == 4 );
		Assert.Equal( 325, clip.DurationTicks );
		Assert.Equal( new[] { 0, 8, 22, 109, 312, 325 }, helper.ScaleKeyframes.Select( key => key.Tick ) );
		Assert.InRange( helper.SampleScale( 0 ).X, 0.37878f, 0.37880f );
		Assert.InRange( helper.SampleScale( 15 ).Y, 0.49242f, 0.49243f );
		Assert.InRange( helper.SampleScale( 230 ).Z, 0.60605f, 0.60607f );
		Assert.InRange( helper.SampleScale( 325 ).X, 0.26807f, 0.26808f );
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

	[Fact]
	public void Arabian_arcade_arm_mesh11_inherits_its_native_arm1_parent_transform()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string wadPath = Path.Combine( root, "OGData", "Data", "levels", "arabian", "sideshow", "arcade.wad" );
		Assert.True( File.Exists( wadPath ), $"Missing Arcade WAD: {wadPath}" );

		using var wad = new OpenTP.WadArchive( wadPath );
		var model = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "arcade.MD2" ).GetData(), writable: false ) );
		int parentIndex = model.Meshes.FindIndex( mesh => NormalizeMeshName( mesh.Name ) == "arm1" );
		int armIndex = model.Meshes.FindIndex( mesh => NormalizeMeshName( mesh.Name ) == "arm" );
		Assert.Equal( 7, parentIndex );
		Assert.Equal( 11, armIndex );
		Assert.Equal( parentIndex, model.Meshes[armIndex].ParentIndex );

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms, parentIndices, inheritParentBasis, meshes: model.Meshes );

		Assert.True( inheritParentBasis[armIndex], "Native Arcade arm mesh 11 is a child of rotated mesh 7 and must inherit its parent transform." );
		var nativeHierarchyTransform = localTransforms[armIndex] * worldTransforms[parentIndex];
		AssertMatrixApproximatelyEqual( nativeHierarchyTransform, worldTransforms[armIndex] );

		var legacyFalseMask = new bool[model.Meshes.Count];
		var transformsWithLegacyMask = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms, parentIndices, legacyFalseMask, meshes: model.Meshes );
		AssertMatrixApproximatelyEqual( nativeHierarchyTransform, transformsWithLegacyMask[armIndex] );
	}

	[Fact]
	public void Arabian_science_and_water_gates_keep_the_native_parent_matrix_chain()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		var fixtures = new[]
		{
			( Level: "arabian", FileName: "gates.md2", ExpectedMeshes: new[] { "swordright", "swordleft" } ),
			( Level: "science", FileName: "Gates.MD2", ExpectedMeshes: new[] { "Rightdoor", "Leftdoor", "lockwheel" } ),
			( Level: "water", FileName: "Gates.MD2", ExpectedMeshes: new[] { "ice gate" } ),
		};

		foreach ( var fixture in fixtures )
		{
			string modelPath = Path.Combine( root, "extracted", "Data", "levels", fixture.Level, "features", "Gates", fixture.FileName );
			Assert.True( File.Exists( modelPath ), $"Missing {fixture.Level} Gates model: {modelPath}" );
			var model = new OpenTP.ModelFile( modelPath );
			var meshNames = OpenTP.ModelTransformComposer.GetMeshNames( model.Meshes );
			foreach ( string expectedName in fixture.ExpectedMeshes )
				Assert.Contains( expectedName, meshNames, StringComparer.OrdinalIgnoreCase );

			var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
			var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
			var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
			var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
				localTransforms, parentIndices, inheritParentBasis, meshes: model.Meshes );

			for ( int meshIndex = 0; meshIndex < model.Meshes.Count; meshIndex++ )
			{
				int parentIndex = parentIndices[meshIndex];
				if ( parentIndex < 0 )
					continue;

				Assert.InRange( parentIndex, 0, meshIndex - 1 );
				Assert.True( inheritParentBasis[meshIndex],
					$"{fixture.Level} Gates mesh {meshIndex} ({meshNames[meshIndex]}) must inherit parent mesh {parentIndex} per the native tree walk." );
				AssertMatrixApproximatelyEqual( localTransforms[meshIndex] * worldTransforms[parentIndex], worldTransforms[meshIndex] );
			}
		}
	}

	[Fact]
	public void Arabian_seccami_camera_inherits_the_animated_housing_transform()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string facilityPath = Path.Combine( root, "extracted", "Data", "levels", "arabian", "facilities", "seccam" );
		var model = new OpenTP.ModelFile( Path.Combine( facilityPath, "seccam.MD2" ) );
		var animationFile = new OpenTP.ModelFile( Path.Combine( facilityPath, "seccami.MD2" ) );
		var transformPlayback = Assert.IsType<OpenTP.ModelFile.CompactTransformPlaybackData>( animationFile.CompactAnimation?.TransformPlayback );
		var track = Assert.Single( transformPlayback.Tracks );
		Assert.Equal( 2, track.TargetMeshIndex );

		var meshNames = OpenTP.ModelTransformComposer.GetMeshNames( model.Meshes );
		int housingIndex = Array.FindIndex( meshNames, name => string.Equals( name, "housing", StringComparison.OrdinalIgnoreCase ) );
		int cameraIndex = Array.FindIndex( meshNames, name => string.Equals( name, "camera", StringComparison.OrdinalIgnoreCase ) );
		Assert.Equal( 2, housingIndex );
		Assert.Equal( 3, cameraIndex );
		Assert.Equal( housingIndex, model.Meshes[cameraIndex].ParentIndex );

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var baselineTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms, parentIndices, inheritParentBasis, meshes: model.Meshes );
		var animatedRotations = new System.Numerics.Quaternion?[model.Meshes.Count];
		animatedRotations[housingIndex] = track.RotationKeyframes.Single( key => key.TimeMs == 135 ).Rotation;
		var animatedTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms, parentIndices, inheritParentBasis, animatedRotations, model.Meshes );

		Assert.True( inheritParentBasis[cameraIndex], "Camera mesh 3 is a native child of animated housing mesh 2 and must inherit its transform." );
		AssertMatrixApproximatelyEqual( localTransforms[cameraIndex] * animatedTransforms[housingIndex], animatedTransforms[cameraIndex] );
		Assert.NotEqual( baselineTransforms[cameraIndex], animatedTransforms[cameraIndex] );
	}

	[Fact]
	public void Science_advisor_ticket_inherits_parent_transform_when_parent_is_later_in_mesh_table()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string modelPath = Path.Combine( root, "extracted", "Data", "levels", "science", "advisor", "Advisor_SCI.MD2" );
		var model = new OpenTP.ModelFile( modelPath );
		int childIndex = model.Meshes.FindIndex( mesh => NormalizeMeshName( mesh.Name ) == "Ticket" );
		Assert.Equal( 2, childIndex );
		int parentIndex = model.Meshes[childIndex].ParentIndex;
		Assert.Equal( 36, parentIndex );
		Assert.True( parentIndex > childIndex, "This native parent is later in the MD2 mesh table; composition must follow the hierarchy, not table order." );

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var inheritParentBasis = OpenTP.ModelTransformComposer.ComputeParentBasisInheritance( model.Meshes );
		var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms, parentIndices, inheritParentBasis, meshes: model.Meshes );

		Assert.True( inheritParentBasis[childIndex], "Native Ticket mesh 2 is a child of mesh 36 and must inherit its parent transform." );
		AssertMatrixApproximatelyEqual( localTransforms[childIndex] * worldTransforms[parentIndex], worldTransforms[childIndex] );
	}

	[Fact]
	public void Arabian_info_kiosk_stays_over_its_native_footprint()
		=> AssertFacilityBodyFitsFootprint( "info.wad", "info.MD2", "foodkiosk" );

	[Fact]
	public void Arabian_staff_room_stays_over_its_native_footprint()
		=> AssertFacilityBodyFitsFootprint( "staffrm.wad", "staffrm.MD2", "tent" );

	private static void AssertFacilityBodyFitsFootprint( string wadName, string modelFileName, string bodyMeshName )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string wadPath = Path.Combine( root, "OGData", "Data", "levels", "arabian", "facilities", wadName );
		Assert.True( File.Exists( wadPath ), $"Missing facility WAD: {wadPath}" );

		using var wad = new OpenTP.WadArchive( wadPath );
		var model = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( modelFileName ).GetData(), writable: false ) );
		var meshNames = OpenTP.ModelTransformComposer.GetMeshNames( model.Meshes );
		int footprintIndex = Array.FindIndex( meshNames, name => string.Equals( name, "base", StringComparison.OrdinalIgnoreCase ) );
		int bodyIndex = Array.FindIndex( meshNames, name => string.Equals( name, bodyMeshName, StringComparison.OrdinalIgnoreCase ) );
		Assert.True( footprintIndex >= 0, $"{wadName} is missing its base footprint mesh." );
		Assert.True( bodyIndex >= 0, $"{wadName} is missing body mesh {bodyMeshName}." );
		Assert.Equal( footprintIndex, model.Meshes[bodyIndex].ParentIndex );

		var localTransforms = OpenTP.ModelTransformComposer.NormalizeLocalTransforms( model.Meshes );
		var parentIndices = model.Meshes.Select( mesh => mesh.ParentIndex ).ToArray();
		var worldTransforms = OpenTP.ModelTransformComposer.ComposeMeshTransforms(
			localTransforms, parentIndices, meshes: model.Meshes );
		AssertMatrixApproximatelyEqual(
			localTransforms[bodyIndex] * worldTransforms[footprintIndex],
			worldTransforms[bodyIndex] );
		var footprint = GetTransformedMeshBounds( model.Meshes[footprintIndex], worldTransforms[footprintIndex] );
		var body = GetTransformedMeshBounds( model.Meshes[bodyIndex], worldTransforms[bodyIndex] );

		const float tolerance = 1f;
		Assert.True( MathF.Abs( footprint.MaxY - footprint.MinY ) <= 0.01f,
			$"{wadName} base should be a flat footprint; bounds were {footprint}." );
		Assert.True( body.MinX >= footprint.MinX - tolerance && body.MaxX <= footprint.MaxX + tolerance &&
			body.MinZ >= footprint.MinZ - tolerance && body.MaxZ <= footprint.MaxZ + tolerance,
			$"{wadName} body {bodyMeshName} escaped its base footprint: base {footprint}, body {body}." );
	}

	private static (float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ) GetTransformedMeshBounds(
		OpenTP.ModelFile.Mesh mesh,
		System.Numerics.Matrix4x4 transform )
	{
		var positions = mesh.Vertices.Select( vertex => System.Numerics.Vector3.Transform(
			new System.Numerics.Vector3( vertex.Position.X, vertex.Position.Y, vertex.Position.Z ), transform ) ).ToArray();
		return (
			positions.Min( position => position.X ), positions.Max( position => position.X ),
			positions.Min( position => position.Y ), positions.Max( position => position.Y ),
			positions.Min( position => position.Z ), positions.Max( position => position.Z ) );
	}

	private static void AssertMatrixApproximatelyEqual( System.Numerics.Matrix4x4 expected, System.Numerics.Matrix4x4 actual )
	{
		var expectedValues = new[]
		{
			expected.M11, expected.M12, expected.M13, expected.M14,
			expected.M21, expected.M22, expected.M23, expected.M24,
			expected.M31, expected.M32, expected.M33, expected.M34,
			expected.M41, expected.M42, expected.M43, expected.M44,
		};
		var actualValues = new[]
		{
			actual.M11, actual.M12, actual.M13, actual.M14,
			actual.M21, actual.M22, actual.M23, actual.M24,
			actual.M31, actual.M32, actual.M33, actual.M34,
			actual.M41, actual.M42, actual.M43, actual.M44,
		};
		for ( int i = 0; i < expectedValues.Length; i++ )
			Assert.True( MathF.Abs( expectedValues[i] - actualValues[i] ) <= 0.0001f,
				$"Matrix element {i} differed: expected {expectedValues[i]}, actual {actualValues[i]}" );
	}

	private static string NormalizeMeshName( string? name )
		=> (name ?? string.Empty).TrimEnd( '\0' ).Trim();
}
