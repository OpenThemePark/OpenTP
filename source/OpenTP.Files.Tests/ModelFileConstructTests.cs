namespace OpenTP.Files.Tests;

public sealed class ModelFileConstructTests
{
	[Fact]
	public void UnknownConstruct_tracks_capture_authored_positions_and_step_ticks()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string rockMcPath = Path.Combine( root, "extracted", "Data", "levels", "science", "features", "rock_m", "rock_mc.MD2" );
		string rockSmcPath = Path.Combine( root, "extracted", "Data", "levels", "science", "features", "rock_sm", "rock_smc.MD2" );

		Assert.True( File.Exists( rockMcPath ), $"Missing test asset: {rockMcPath}" );
		Assert.True( File.Exists( rockSmcPath ), $"Missing test asset: {rockSmcPath}" );

		var rockMc = new OpenTP.ModelFile( rockMcPath );
		var rockSmc = new OpenTP.ModelFile( rockSmcPath );

		Assert.NotNull( rockMc.UnknownConstructAnimation );
		Assert.Equal( 2, rockMc.UnknownConstructAnimation!.Tracks.Length );

		var rockMcTrack0 = rockMc.UnknownConstructAnimation.Tracks[0];
		Assert.Equal( 1, rockMcTrack0.TargetMeshIndex );
		Assert.NotNull( rockMcTrack0.RawPositionKeyframes );
		Assert.Equal( 10, rockMcTrack0.RawPositionKeyframes!.Length );
		Assert.Equal( 9.987766f, rockMcTrack0.RawPositionKeyframes[0].X, 5 );
		Assert.Equal( -6.041827f, rockMcTrack0.RawPositionKeyframes[0].Y, 5 );
		Assert.Equal( 9.995897f, rockMcTrack0.RawPositionKeyframes[0].Z, 5 );

		var rockMcTrack1 = rockMc.UnknownConstructAnimation.Tracks[1];
		Assert.Equal( 2, rockMcTrack1.TargetMeshIndex );
		Assert.Null( rockMcTrack1.RawPositionKeyframes );
		Assert.NotNull( rockMcTrack1.BuildStepTicks );
		Assert.Equal( Enumerable.Range( 0, 36 ).ToArray(), rockMcTrack1.BuildStepTicks );

		Assert.NotNull( rockSmc.UnknownConstructAnimation );
		Assert.Single( rockSmc.UnknownConstructAnimation!.Tracks );

		var rockSmcTrack = rockSmc.UnknownConstructAnimation.Tracks[0];
		Assert.Equal( 1, rockSmcTrack.TargetMeshIndex );
		Assert.Null( rockSmcTrack.RawPositionKeyframes );
		Assert.NotNull( rockSmcTrack.BuildStepTicks );
		Assert.Equal( new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, rockSmcTrack.BuildStepTicks!.Take( 10 ).ToArray() );
		Assert.Equal( new[] { 31, 34, 36, 37, 39, 41, 45, 50 }, rockSmcTrack.BuildStepTicks.TakeLast( 8 ).ToArray() );
	}
}
