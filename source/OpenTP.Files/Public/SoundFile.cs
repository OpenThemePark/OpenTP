namespace OpenTP;

// BIG SHOUT TO Toksisitee - https://github.com/Toksisitee/PopSoundEditor

public class SoundFile : BaseFormat
{
	private ExpandedMemoryStream memoryStream = null!;
	public byte[] buffer = Array.Empty<byte>();

	public SoundFile( string path )
	{
		ReadFromFile( path );
	}

	public SoundFile( Stream stream )
	{
		ReadFromStream( stream );
	}

	public void Dispose()
	{
		memoryStream.Dispose();
	}

	protected override void ReadFromStream( Stream stream )
	{
		// Set up read buffer
		var tempStreamReader = new StreamReader( stream );
		var fileLength = (int)tempStreamReader.BaseStream.Length;

		buffer = new byte[fileLength];
		tempStreamReader.BaseStream.Read( buffer, 0, fileLength );
		tempStreamReader.Close();

		memoryStream = new ExpandedMemoryStream( buffer );
	}

	public MP2File GetFile( MemoryStream stream, int offset = 0, bool dataOnly = false )
	{
		/*
		 * 4 bytes: Header size
		 * 4 bytes: Data size
		 * 16 bytes: File name (usually null terminated)
		 * 4 bytes: Sample rate
		 * 4 bytes: Resolution
		 * 4 bytes: Sound type
		 * 4 bytes: Unknown
		 * 4 bytes: Samples
		 * 4 bytes: Unknown
		 * n bytes: File data
		*/

		memoryStream.Seek( offset, SeekOrigin.Begin );
		long streamLength = memoryStream.Length;
		if ( offset < 0 || offset + 8L > streamLength )
			throw new InvalidDataException( $"SDT entry offset {offset} is outside stream length {streamLength}." );

		var headerSize = memoryStream.ReadInt32();
		var soundDataSize = memoryStream.ReadInt32();
		if ( headerSize < 32 || headerSize > 256 )
			throw new InvalidDataException( $"Unsupported SDT header size {headerSize} at offset {offset}." );
		if ( soundDataSize < 0 )
			throw new InvalidDataException( $"Negative SDT sound size {soundDataSize} at offset {offset}." );

		long dataSize = (long)headerSize + soundDataSize;
		if ( offset + dataSize > streamLength )
			throw new InvalidDataException( $"SDT entry at offset {offset} extends past stream length {streamLength}." );

		var fileName = memoryStream.ReadString( 16 ).TrimEnd( '\0' );
		
		// Add MP2 to end of file so we can handle it properly
		if ( !fileName.EndsWith( ".mp2" ) )
		{
			bool hasExtension = fileName.Contains( '.' );
			if ( !hasExtension )
			{
				fileName += ".mp2";
			}
			else
			{
				fileName = fileName.Substring( 0, fileName.LastIndexOf( "." ) ) + ".mp2";
			}
		}

		var sampleRate = memoryStream.ReadInt32();
		var bitsPerSample = memoryStream.ReadInt32();
		// In the 40-byte UI bank header the sample count is at +32.
		// Longer headers can include additional fields before the count.
		int soundType = 0, samples = 0;
		if ( headerSize >= 48 )
		{
			soundType = memoryStream.ReadInt32();
			_ = memoryStream.ReadInt32();
			samples = memoryStream.ReadInt32();
		}
		else if ( headerSize == 40 )
			samples = memoryStream.ReadInt32();

		// Always use the declared boundary, including for very short clips.
		memoryStream.Seek( (long)offset + headerSize, SeekOrigin.Begin );
		var soundData = memoryStream.ReadBytes( soundDataSize );

		// We seek back to offset to capture full data set
		memoryStream.Seek ( offset, SeekOrigin.Begin );
		byte[] data = memoryStream.ReadBytes( (int)dataSize );
		
		return new MP2File( headerSize, fileName, soundData, sampleRate, bitsPerSample, soundType, samples, data );
	}
}
