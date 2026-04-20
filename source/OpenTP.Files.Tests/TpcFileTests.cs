using System.Security.Cryptography;

namespace OpenTP.Files.Tests;

public sealed class TpcFileTests
{
	[Fact]
	public void DecodeFrame_reads_row_packed_gardener_sprite()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string path = Path.Combine( root, "extracted", "Data", "esprites", "Generic", "Gardeners", "Spr_gd.tpc" );

		Assert.True( File.Exists( path ), $"Missing test asset: {path}" );

		var tpc = new TPCFile( path );
		byte[] rgba = tpc.DecodeFrame( 0 );

		Assert.Equal( 45 * 60 * 4, rgba.Length );
		Assert.Equal( "C372E50847F2C0D1EA8E4C7C4E565E18749E26BBA06F0DD243B8364D55713C98", Convert.ToHexString( SHA256.HashData( rgba ) ) );
	}

	[Fact]
	public void DecodeCompositeFrame_merges_gardener_tpc_and_fpc()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string tpcPath = Path.Combine( root, "extracted", "Data", "esprites", "Generic", "Gardeners", "Spr_gd.tpc" );
		string fpcPath = Path.Combine( root, "extracted", "Data", "esprites", "Generic", "Gardeners", "Spr_gd.fpc" );

		Assert.True( File.Exists( tpcPath ), $"Missing test asset: {tpcPath}" );
		Assert.True( File.Exists( fpcPath ), $"Missing test asset: {fpcPath}" );

		var tpc = new TPCFile( tpcPath );
		var fpc = new TPCFile( fpcPath );

		byte[] rgba = tpc.DecodeCompositeFrame( 0, fpc, out var frame );

		Assert.Equal( (ushort)45, frame.Width );
		Assert.Equal( (ushort)63, frame.Height );
		Assert.Equal( -19, frame.DrawOffsetX );
		Assert.Equal( -63, frame.DrawOffsetY );
		Assert.Equal( 45 * 63 * 4, rgba.Length );
		Assert.Equal( "094FEA5AC34A0C3D8C81DFCD992394DB537C6CE8F5B7549E2508E4DF0B599A3E", Convert.ToHexString( SHA256.HashData( rgba ) ) );
	}
}
