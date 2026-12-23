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
}
