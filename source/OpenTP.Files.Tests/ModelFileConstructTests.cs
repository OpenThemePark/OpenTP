namespace OpenTP.Files.Tests;

public sealed class ModelFileConstructTests
{
	[Fact]
	public void Compact_construction_tracks_capture_authored_positions_and_per_block_ticks()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string rockMcPath = Path.Combine( root, "extracted", "Data", "levels", "science", "features", "rock_m", "rock_mc.MD2" );
		string rockSmcPath = Path.Combine( root, "extracted", "Data", "levels", "science", "features", "rock_sm", "rock_smc.MD2" );

		Assert.True( File.Exists( rockMcPath ), $"Missing test asset: {rockMcPath}" );
		Assert.True( File.Exists( rockSmcPath ), $"Missing test asset: {rockSmcPath}" );

		var rockMc = new OpenTP.ModelFile( rockMcPath );
		var rockSmc = new OpenTP.ModelFile( rockSmcPath );

		// The fallback guessed a single tick list for the whole mesh. These clips
		// have cubic position keys and separate time tables per deforming block.
		var large = Assert.IsType<OpenTP.ModelFile.CompactAnimationData>( rockMc.CompactAnimation );
		var position = Assert.Single( large.PositionTracks );
		Assert.Equal( 1, position.NodeIndex );
		Assert.True( position.Cubic );
		Assert.Equal( new[] { 0, 3, 6, 35 }, position.Times );
		Assert.Equal( 10, position.Points.Length );
		Assert.Equal( 9.987766f, position.Points[0].X, 5 );
		Assert.Equal( -6.041827f, position.Points[0].Y, 5 );
		Assert.Equal( 9.995897f, position.Points[0].Z, 5 );

		var mesh = Assert.Single( large.VertexAnimationTracks );
		Assert.Equal( 2, mesh.SourceTargetMeshIndex );
		Assert.Equal( 7, mesh.DeformingBlocks.Length );
		Assert.Equal( new ushort[] { 0, 1, 2, 3, 5, 6, 7, 8, 9, 11, 13, 18, 35 }, mesh.DeformingBlocks[0].FrameTimes );
		Assert.All( mesh.DeformingBlocks, block => Assert.Equal( 35, block.FrameTimes[^1] ) );

		var small = Assert.IsType<OpenTP.ModelFile.CompactAnimationData>( rockSmc.CompactAnimation );
		Assert.Empty( small.PositionTracks );
		var other = Assert.Single( small.VertexAnimationTracks );
		Assert.Equal( 1, other.SourceTargetMeshIndex );
		Assert.Equal( 11, other.DeformingBlocks.Length );
		Assert.Equal( new ushort[] { 0, 3, 6, 8, 10, 11, 13, 14, 15, 17, 19, 25, 31, 39, 50 }, other.DeformingBlocks[^1].FrameTimes );
		Assert.All( other.DeformingBlocks, block => Assert.Equal( 50, block.FrameTimes[^1] ) );
	}

	[Fact]
	public void Gate_transform_tracks_resolve_to_the_native_mesh_index_not_track_order()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		var fixtures = new[]
		{
			( Level: "arabian", BaseModel: "gates.md2", Companions: new[] { "gatesM1.md2", "gatesM2.md2", "gateso.MD2" }, ExpectedTargets: new[] { "swordright", "swordleft" } ),
			( Level: "science", BaseModel: "Gates.MD2", Companions: new[] { "Gatesm1.MD2", "gatesm2.MD2", "Gatesm4.MD2", "Gateso1.MD2" }, ExpectedTargets: new[] { "Rightdoor", "Leftdoor", "lockwheel" } ),
			( Level: "water", BaseModel: "Gates.MD2", Companions: new[] { "GatesM1.MD2", "GatesM2.MD2", "gatesm3.MD2", "gatesm4.MD2", "gateso1.MD2" }, ExpectedTargets: new[] { "face" } ),
		};

		foreach ( var fixture in fixtures )
		{
			string directory = Path.Combine( root, "extracted", "Data", "levels", fixture.Level, "features", "Gates" );
			string basePath = Path.Combine( directory, fixture.BaseModel );
			Assert.True( File.Exists( basePath ), $"Missing gate base model: {basePath}" );
			var baseModel = new OpenTP.ModelFile( basePath );
			var observedTargets = new HashSet<string>( StringComparer.Ordinal );
			bool hasNonSequentialTarget = false;

			foreach ( string companion in fixture.Companions )
			{
				string companionPath = Path.Combine( directory, companion );
				Assert.True( File.Exists( companionPath ), $"Missing gate companion: {companionPath}" );
				var animation = new OpenTP.ModelFile( companionPath ).CompactAnimation?.TransformPlayback;
				if ( animation == null )
					continue;

				foreach ( var track in animation.Tracks )
				{
					Assert.InRange( track.SourceTargetMeshIndex, 0, baseModel.Meshes.Count - 1 );
					Assert.Equal( track.SourceTargetMeshIndex, track.TargetMeshIndex );
					int resolvedTargetMeshIndex = OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
						track.TargetMeshIndex,
						track.FallbackTargetMeshIndex,
						baseModel.Meshes.Count );
					Assert.InRange( resolvedTargetMeshIndex, 0, baseModel.Meshes.Count - 1 );
					string targetName = baseModel.Meshes[track.SourceTargetMeshIndex].Name.TrimEnd( '\0' );
					observedTargets.Add( targetName );
					Assert.Equal( targetName, baseModel.Meshes[resolvedTargetMeshIndex].Name.TrimEnd( '\0' ) );
					hasNonSequentialTarget |= track.TrackIndex != resolvedTargetMeshIndex;
				}
			}

			Assert.True( hasNonSequentialTarget, $"{fixture.Level} did not exercise a native target distinct from track order." );

			foreach ( string expectedTarget in fixture.ExpectedTargets )
				Assert.Contains( expectedTarget, observedTargets );
		}
	}

	[Fact]
	public void Gate_open_sections_resolve_each_track_to_its_native_mesh()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		var fixtures = new[]
		{
			( Level: "arabian", BaseModel: "gates.md2", OpenSection: 0, Companion: "gatesM1.md2",
				ExpectedTracks: new[] { (Index: 0, MeshIndex: 1, Name: "swordright"), (Index: 1, MeshIndex: 5, Name: "swordleft") } ),
			( Level: "science", BaseModel: "Gates.MD2", OpenSection: 1, Companion: "gatesm2.MD2",
				ExpectedTracks: new[] { (Index: 2, MeshIndex: 5, Name: "Leftdoor"), (Index: 3, MeshIndex: 6, Name: "lockwheel"), (Index: 4, MeshIndex: 7, Name: "Rightdoor") } ),
			( Level: "water", BaseModel: "Gates.MD2", OpenSection: 1, Companion: "GatesM2.MD2",
				ExpectedTracks: new[] { (Index: 0, MeshIndex: 1, Name: "face") } ),
		};

		foreach ( var fixture in fixtures )
		{
			string companion = fixture.Companion;
			Assert.Equal( companion, OpenTP.RseClips.FileNames( "gates", 5, fixture.OpenSection ).First(), ignoreCase: true );

			string directory = Path.Combine( root, "extracted", "Data", "levels", fixture.Level, "features", "Gates" );
			var baseModel = new OpenTP.ModelFile( Path.Combine( directory, fixture.BaseModel ) );
			var playback = new OpenTP.ModelFile( Path.Combine( directory, companion ) ).CompactAnimation?.TransformPlayback;
			Assert.NotNull( playback );
			var tracks = playback!.Tracks.OrderBy( track => track.TrackIndex ).ToArray();
			Assert.Equal( fixture.ExpectedTracks.Length, tracks.Length );

			for ( int i = 0; i < tracks.Length; i++ )
			{
				var expected = fixture.ExpectedTracks[i];
				var track = tracks[i];
				Assert.Equal( expected.Index, track.TrackIndex );
				Assert.Equal( expected.MeshIndex, track.SourceTargetMeshIndex );
				Assert.Equal( expected.MeshIndex, track.TargetMeshIndex );

				int resolved = OpenTP.CompactTransformTargetResolver.ResolveBaseMeshIndex(
					track.TargetMeshIndex, track.FallbackTargetMeshIndex, baseModel.Meshes.Count );
				Assert.Equal( expected.MeshIndex, resolved );
				Assert.Equal( expected.Name, baseModel.Meshes[resolved].Name.TrimEnd( '\0' ) );
			}
		}
	}
}
