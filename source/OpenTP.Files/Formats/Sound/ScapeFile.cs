using System;
using System.Collections.Generic;
using System.IO;

namespace OpenTP;

/// <summary>
/// levels/&lt;park&gt;/scape.omp: the park's fixed ambient sounds and particle emitters.
/// Reader: Game.exe 006a6110. Positions and extents are in 1/1024 world units.
/// </summary>
public sealed class ScapeFile
{
    public enum RecordKind { PointSound = 1, Particle = 2, AreaSound = 3 }

    /// <param name="Kind">How the record is played.</param>
    /// <param name="LevelBank">Sounds: false selects global cat_ambient, true the park's.</param>
    /// <param name="Id">Sound id, or particle id for <see cref="RecordKind.Particle"/>.</param>
    /// <param name="Size">Point sound: half of the native request's seventh argument.</param>
    /// <param name="SpanX">Area sound: signed rectangle extent from X.</param>
    /// <param name="SpanZ">Area sound: signed rectangle extent from Z.</param>
    public sealed record Entry( RecordKind Kind, bool LevelBank, int Id, int X, int Y, int Z,
        int Size, int SpanX, int SpanZ );

    private const uint Magic = 0x5F4A424F; // "OBJ_"
    private const int RecordBytes = 60;

    public IReadOnlyList<Entry> Entries { get; }

    public ScapeFile( byte[] data )
    {
        using var reader = new BinaryReader( new MemoryStream( data ) );
        if ( data.Length < 12 || reader.ReadUInt32() != Magic )
            throw new InvalidDataException( "Not an OBJ_ scape file" );
        int count = reader.ReadInt32();
        int size = reader.ReadInt32();
        if ( count < 0 || size != RecordBytes || data.Length - 12 < (long)count * size )
            throw new InvalidDataException( "Invalid scape record table" );

        var entries = new List<Entry>( count );
        for ( int i = 0; i < count; i++ )
        {
            reader.BaseStream.Position = 12 + (long)i * size;
            var v = new int[9];
            for ( int f = 0; f < v.Length; f++ ) v[f] = reader.ReadInt32();
            var kind = (RecordKind)v[0];
            if ( !Enum.IsDefined( kind ) ) continue; // the native reader skips other types

            // Particle records keep their id where sounds keep the bank selector.
            entries.Add( kind == RecordKind.Particle
                ? new Entry( kind, false, v[1], v[3], v[4], v[5], 0, 0, 0 )
                : new Entry( kind, v[1] != 0, v[2], v[3], v[4], v[5], v[6], v[7], v[8] ) );
        }
        Entries = entries;
    }
}
