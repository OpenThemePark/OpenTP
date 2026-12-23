namespace OpenTP.Files.Tests;

public sealed class CompactMovementTests
{
	[Theory]
	[InlineData( "water", "gatesm3.MD2", "walface", 26, 8 )]
	[InlineData( "water", "gateso2.MD2", "walface", 26, 8 )]
	[InlineData( "science", "Gatesm3.MD2", "lightning", 216, 3 )]
	public void Gate_texture_tracks_address_the_base_material_by_slot(
		string level, string file, string prefix, int count, int frames )
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "../../../../.." ) );
		using var wad = new WadArchive( Path.Combine( root, $"OGData/Data/levels/{level}/features/Gates.wad" ) );
		var model = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "Gates.MD2" ).GetData() ) );
		var clip = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( file ).GetData() ) ).CompactAnimation!;
		var track = Assert.Single( clip.TextureTracks );
		var names = model.TextureSequences[track.Slot];
		Assert.Equal( count, track.Ticks.Length );
		Assert.Equal( Enumerable.Range( 1, frames ).Select( n => $"{prefix}{n:00}" ),
			track.Frames.Distinct().Order().Select( index => names[index] ) );
		Assert.Equal( 0, track.Sample( 0 ) );
		Assert.Equal( 0, track.Sample( track.Ticks[1] - 1 ) );
		Assert.Equal( 1, track.Sample( track.Ticks[1] ) );
		if ( level == "water" )
		{
			Assert.Equal( 7, track.Sample( 82 ) );
			Assert.Equal( 6, track.Sample( 85 ) );
			Assert.Equal( 1, track.Sample( 99 ) );
		}
		else Assert.Equal( 0, track.Sample( 6 ) );
	}

	[Fact]
	public void Deployment_combines_constant_corners_with_animated_blocks_and_a_dense_camera()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "../../../../.." ) );
		using var wad = new WadArchive( Path.Combine( root, "OGData/Data/levels/science/obstacles/Bridge.wad" ) );
		var clip = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "bridgem2.MD2" ).GetData() ) ).CompactAnimation!;
		var center = Assert.Single( clip.VertexAnimationTracks, t => (t.SourceTargetMeshIndex & 65535) == 2 );
		Assert.Empty( center.BaseIndices );
		Assert.Equal( 4, Assert.Single( center.DeformingBlocks ).VertexIndices.Length );
		var right = Assert.Single( clip.VertexAnimationTracks, t => (t.SourceTargetMeshIndex & 65535) == 3 );
		Assert.Equal( new ushort[] { 1, 4 }, right.BaseIndices );
		var anchor = Assert.Single( clip.PositionTracks, t => t.NodeIndex == 3 ).Sample( 700 );
		Assert.All( right.BasePositions, p => Assert.InRange( (anchor + p).Z, 198f, 223f ) );
		Assert.Equal( Enumerable.Range( 0, 8 ), right.BaseIndices.Concat(
			right.DeformingBlocks.SelectMany( b => b.VertexIndices ) ).Select( v => (int)v ).Order() );
		var camera = Assert.Single( clip.PositionTracks, t => t.Cubic && t.Times.Length == 701 );
		Assert.InRange( camera.Sample( 0 ).X, 564f, 565f );
		Assert.InRange( camera.Sample( 700 ).X, 747f, 748f );
	}

	[Fact]
	public void Final_movement_uses_separate_rotation_and_scale_counts()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "../../../../.." ) );
		using var wad = new WadArchive( Path.Combine( root, "OGData/Data/levels/arabian/obstacles/Bridge.wad" ) );
		var clip = new OpenTP.ModelFile( new MemoryStream( wad.GetFile( "bridgem3.MD2" ).GetData() ) ).CompactAnimation!;
		var ramp = Assert.Single( clip.TransformPlayback!.Tracks, t => (t.SourceTargetMeshIndex & 65535) == 29 );
		Assert.Equal( new[] { 0, 49 }, ramp.RotationKeyframes.Select( k => k.TimeMs ) );
		Assert.InRange( Math.Abs( ramp.RotationKeyframes[^1].Rotation.W ), 0.999f, 1f );
	}
}
