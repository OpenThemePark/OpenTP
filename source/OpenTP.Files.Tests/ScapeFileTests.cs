namespace OpenTP.Files.Tests;

public sealed class ScapeFileTests
{
	[Fact]
	public void Sound_and_particle_records_keep_their_id_in_different_fields()
	{
		var file = new OpenTP.ScapeFile( Build(
			new[] { 1, 0, 8, 407500, 0, 452500, 50000, 0, 0 },
			new[] { 2, 20, 0, 400000, 17000, 470800, 0, 0, 0 },
			new[] { 3, 1, 7, 555500, 0, 491000, 0, 100000, -66000 } ) );

		Assert.Equal( new OpenTP.ScapeFile.Entry( OpenTP.ScapeFile.RecordKind.PointSound, false, 8,
			407500, 0, 452500, 50000, 0, 0 ), file.Entries[0] );
		Assert.Equal( OpenTP.ScapeFile.RecordKind.Particle, file.Entries[1].Kind );
		Assert.Equal( 20, file.Entries[1].Id );
		Assert.True( file.Entries[2].LevelBank );
		Assert.Equal( -66000, file.Entries[2].SpanZ );
	}

	[Fact]
	public void Truncated_record_table_is_rejected()
	{
		var bytes = Build( new[] { 1, 0, 8, 0, 0, 0, 0, 0, 0 } );
		Array.Resize( ref bytes, bytes.Length - 1 );

		Assert.Throws<InvalidDataException>( () => new OpenTP.ScapeFile( bytes ) );
	}

	private static byte[] Build( params int[][] records )
	{
		var stream = new MemoryStream();
		var writer = new BinaryWriter( stream );
		writer.Write( 0x5F4A424Fu );
		writer.Write( records.Length );
		writer.Write( 60 );
		foreach ( var record in records )
		{
			var bytes = new byte[60];
			Buffer.BlockCopy( record, 0, bytes, 0, record.Length * 4 );
			writer.Write( bytes );
		}
		return stream.ToArray();
	}
}
