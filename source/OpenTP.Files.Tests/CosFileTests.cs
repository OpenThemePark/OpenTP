using OpenTP;
using Xunit;

public class CosFileTests
{
	private static byte[] Design()
	{
		var stream = new MemoryStream();
		var writer = new BinaryWriter( stream );
		writer.Write( 2 );
		for ( int i = 0; i < 33; i++ )
		{
			writer.Write( (ushort)(i < 3 ? "The"[i] : 0) );
			writer.Write( (ushort)(i < 4 ? "King"[i] : 0) );
		}
		foreach ( var value in new[] { 0, 3185, 16328, 7, 0, 18, 14 } )
			writer.Write( value );
		writer.Write( new byte[40 * 40 * 8] );
		writer.Write( 1 );
		writer.Write( 8 );
		writer.Write( -1 );
		writer.Write( (byte)1 );
		writer.Write( (byte)0 );
		writer.Write( 7 );
		writer.Write( 2 );
		foreach ( var value in new[] { 1f, 0.5f, 0.25f, -0.5f } )
			writer.Write( value );
		writer.Write( 1 );
		writer.Write( 42 );
		return stream.ToArray();
	}

	[Fact]
	public void ReadsNameHeaderAndPylons()
	{
		var design = CosFile.Parse( Design() );
		Assert.Equal( "The", design.NameFirst );
		Assert.Equal( "King", design.NameSecond );
		Assert.Equal( 3185, design.ObjectId );
		var pylon = Assert.Single( design.Pylons );
		Assert.Equal( new CosCell( 8, -1, true, false ), pylon.Cell );
		Assert.Equal( 2, pylon.Kind );
		Assert.Equal( -0.5f, pylon.ValueDC );
		Assert.Equal( [42], pylon.Segments );
	}

	[Fact]
	public void RefusesATruncatedFile()
		=> Assert.Throws<InvalidDataException>( () => CosFile.Parse( Design()[..^2] ) );

	// Set OPENTPI_INC to check the designs of an install.
	[Fact]
	public void ReadsTheInstalledDesigns()
	{
		var install = Environment.GetEnvironmentVariable( "OPENTPI_INC" );
		if ( string.IsNullOrEmpty( install ) )
			return;
		foreach ( var file in Directory.EnumerateFiles( Path.Combine( install, "Data" ), "*.cos", SearchOption.AllDirectories ) )
		{
			var design = CosFile.Parse( File.ReadAllBytes( file ) );
			Assert.NotEmpty( design.Pylons );
		}
	}
}
