using System.Text;

namespace OpenTP;

/// <summary>
/// Bullfrog Unicode to Multibyte table (.dat, magic "BFUM").
/// Stores the per-language character list used by locale assets.
/// </summary>
public sealed class BFUMReader : BaseFormat
{
	private byte[] _buffer = [];

	public ushort CharacterCount { get; private set; }
	public ushort EncodingMarker { get; private set; }

	public BFUMReader( string path ) => ReadFromFile( path );
	public BFUMReader( Stream stream ) => ReadFromStream( stream );

	protected override void ReadFromStream( Stream stream )
	{
		using var reader = new BinaryReader( stream, Encoding.Unicode, leaveOpen: true );
		_buffer = reader.ReadBytes( (int)stream.Length );

		using var memory = new MemoryStream( _buffer, writable: false );
		using var binary = new BinaryReader( memory, Encoding.Unicode, leaveOpen: false );

		var magic = new string( binary.ReadChars( 4 ) );
		if ( magic != "BFUM" )
			throw new InvalidDataException( $"Magic number did not match: {magic}" );

		EncodingMarker = binary.ReadUInt16();
		CharacterCount = binary.ReadUInt16();
	}

	public List<char> CharacterArray()
	{
		using var memory = new MemoryStream( _buffer, writable: false );
		using var reader = new BinaryReader( memory, Encoding.Unicode, leaveOpen: false );
		reader.BaseStream.Seek( 8, SeekOrigin.Begin );

		var characters = new List<char>( CharacterCount );
		for ( int i = 0; i < CharacterCount; i++ )
		{
			var bytes = reader.ReadBytes( 2 );
			if ( bytes.Length < 2 )
				throw new InvalidDataException( $"Unexpected end of BFUM data at character {i}." );

			characters.AddRange( Encoding.Unicode.GetChars( bytes ) );
		}

		return characters;
	}
}
