using System.Text;

namespace OpenTP.Files.Tests;

internal static class RseTestData
{
	public static uint Address( int wordOffset ) => 0x20000000u | (uint)wordOffset;

	public static RseFile BuildFile(
		uint[] words,
		int variableCount = 0,
		int stackSize = 0,
		int limboSize = 0,
		int bounceSize = 0,
		int walkSize = 0,
		params string[] strings )
	{
		byte[] bytes = BuildBytes( words, variableCount, stackSize, limboSize, bounceSize, walkSize, strings );
		return new RseFile( new MemoryStream( bytes, writable: false ) );
	}

	public static byte[] BuildBytes(
		uint[] words,
		int variableCount = 0,
		int stackSize = 0,
		int limboSize = 0,
		int bounceSize = 0,
		int walkSize = 0,
		params string[] strings )
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter( stream, Encoding.ASCII, leaveOpen: true );

		writer.Write( Encoding.ASCII.GetBytes( "RSSEQ" ) );
		writer.Write( (byte)0x0F );
		writer.Write( (ushort)1 );
		writer.Write( variableCount );
		writer.Write( stackSize );
		writer.Write( 50 );
		writer.Write( limboSize );
		writer.Write( bounceSize );
		writer.Write( walkSize );
		writer.Write( Encoding.ASCII.GetBytes( "Pad Pad Pad Pad " ) );
		writer.Write( words.Length );
		foreach ( uint word in words )
			writer.Write( word );

		foreach ( string text in strings )
		{
			byte[] stringBytes = Encoding.ASCII.GetBytes( text + '\0' );
			writer.Write( stringBytes.Length );
			writer.Write( stringBytes );
		}

		writer.Flush();
		return stream.ToArray();
	}

	public static uint Literal( int value ) => (uint)value & 0x00FFFFFFu;

	public static uint Opcode( RseOpcode opcode ) => 0x80000000u | (uint)opcode;

	public static uint String( int index ) => 0x10000000u | (uint)index;

	public static uint Variable( int index ) => 0x40000000u | (uint)index;
}
