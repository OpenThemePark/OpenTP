using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OpenTPW;

public sealed class LipFile : BaseFormat
{
	public uint[] Entries { get; private set; } = Array.Empty<uint>();

	public double[] Times => Entries.Select( x => x / 65536.0 ).ToArray();

	public LipFile( string path )
	{
		ReadFromFile( path );
	}

	public LipFile( Stream stream )
	{
		ReadFromStream( stream );
	}

	protected override void ReadFromStream( Stream stream )
	{
		using var reader = new BinaryReader( stream, Encoding.ASCII, true );
		var entries = new List<uint>();

		while ( reader.BaseStream.Position + 4 <= reader.BaseStream.Length )
		{
			var value = reader.ReadUInt32();
			if ( value == 0xFFFFFFFFu )
				break;

			entries.Add( value );
		}

		Entries = entries.ToArray();
	}
}
