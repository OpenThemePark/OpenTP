using AuroraCompressionSettings = global::AuroraLib.Compression.CompressionSettings;
using AuroraCompresionStrategy = global::AuroraLib.Compression.CompresionStrategy;
using AuroraRefPack = global::AuroraLib.Compression.Formats.EA.RefPack;
using System.Text;

namespace OpenTPW;

public readonly record struct WadArchiveWriterEntry(
	string InternalPath,
	byte[] Data,
	uint ExtraMetadata = 0,
	uint? PreferredCompressionFlag = null,
	byte[]? PreferredStoredData = null,
	int? PreferredDecompressedSize = null );

public static class WadArchiveWriter
{
	private const uint WadMagic = 0x42465744;
	private const uint WadVersion = 2;
	private const int HeaderSize = 0x58;
	private const int EntrySize = 0x28;

	public static void WriteFromDirectory( string sourceDirectory, string outputPath )
	{
		if ( string.IsNullOrWhiteSpace( sourceDirectory ) )
			throw new ArgumentException( "Source directory is required.", nameof( sourceDirectory ) );
		if ( !Directory.Exists( sourceDirectory ) )
			throw new DirectoryNotFoundException( sourceDirectory );

		var entryHints = LoadNearbyEntryHints( sourceDirectory );
		var entries = EnumerateArchiveEntriesFromDirectory( sourceDirectory )
			.Select( internalPath =>
			{
				byte[] fileData = File.ReadAllBytes( Path.Combine( sourceDirectory, internalPath.Replace( '\\', Path.DirectorySeparatorChar ) ) );
				if ( entryHints.TryGetValue( internalPath, out var hint ) )
				{
					bool canReuseStoredData = hint.DecodedData is not null && hint.DecodedData.AsSpan().SequenceEqual( fileData );
					return new WadArchiveWriterEntry(
						internalPath,
						fileData,
						hint.ExtraMetadata,
						hint.PreferredCompressionFlag,
						canReuseStoredData ? hint.StoredData : null,
						canReuseStoredData ? hint.PreferredDecompressedSize : null );
				}

				return new WadArchiveWriterEntry(
					internalPath,
					fileData,
					ComputeDirectPackMetadata( internalPath ) );
			} )
			.ToList();

		Write( outputPath, entries );
	}

	public static void Write( string outputPath, IReadOnlyList<WadArchiveWriterEntry> entries )
	{
		ArgumentNullException.ThrowIfNull( outputPath );
		using var stream = File.Create( outputPath );
		Write( stream, entries );
	}

	public static void Write( Stream stream, IReadOnlyList<WadArchiveWriterEntry> entries )
	{
		ArgumentNullException.ThrowIfNull( stream );
		ArgumentNullException.ThrowIfNull( entries );

		var normalizedEntries = entries
			.Select( entry => new NormalizedEntry(
				NormalizeInternalPath( entry.InternalPath ),
				entry.Data ?? throw new ArgumentException( $"Entry '{entry.InternalPath}' data cannot be null.", nameof( entries ) ),
				entry.ExtraMetadata,
				entry.PreferredCompressionFlag,
				entry.PreferredStoredData,
				entry.PreferredDecompressedSize ) )
			.ToList();

		var fileCount = normalizedEntries.Count;
		var entryTableSize = checked( fileCount * EntrySize );
		var dataOffset = HeaderSize + entryTableSize;

		var stringRecords = new List<byte[]>( fileCount );
		var dataOffsets = new List<int>( fileCount );
		var nameOffsets = new List<int>( fileCount );
		var packedEntries = new List<PackedEntry>( fileCount );
		var serializedNames = BuildSerializedNames( normalizedEntries );

		int currentDataOffset = dataOffset;
			foreach ( var entry in normalizedEntries )
			{
				var packedEntry = PackData( entry.Data, entry.PreferredCompressionFlag, entry.PreferredStoredData, entry.PreferredDecompressedSize );
				packedEntries.Add( packedEntry );
			dataOffsets.Add( currentDataOffset );
			currentDataOffset = checked( currentDataOffset + packedEntry.StoredData.Length );
		}

		int stringTableOffset = currentDataOffset;
		int currentNameOffset = stringTableOffset;
		foreach ( var serializedName in serializedNames )
		{
			byte[] encodedName = Encoding.ASCII.GetBytes( serializedName + '\0' );
			stringRecords.Add( encodedName );
			nameOffsets.Add( currentNameOffset );
			currentNameOffset = checked( currentNameOffset + encodedName.Length );
		}

		using var writer = new BinaryWriter( stream, Encoding.ASCII, leaveOpen: true );
		writer.Write( WadMagic );
		writer.Write( WadVersion );
		writer.Write( new byte[64] );
		writer.Write( fileCount );
		writer.Write( stringTableOffset );
		writer.Write( currentNameOffset - stringTableOffset );
		writer.Write( 0 );

		for ( int i = 0; i < normalizedEntries.Count; i++ )
		{
			var entry = normalizedEntries[i];
			var packedEntry = packedEntries[i];
			writer.Write( entry.ExtraMetadata );
			writer.Write( nameOffsets[i] );
			writer.Write( stringRecords[i].Length );
			writer.Write( dataOffsets[i] );
			writer.Write( packedEntry.StoredData.Length );
			writer.Write( packedEntry.CompressionFlag );
			writer.Write( packedEntry.DecompressedSize );
			writer.Write( 0 );
			writer.Write( 0 );
			writer.Write( 0 );
		}

		foreach ( var packedEntry in packedEntries )
			writer.Write( packedEntry.StoredData );

		foreach ( var record in stringRecords )
			writer.Write( record );
	}

	private static string NormalizeInternalPath( string path )
	{
		ArgumentException.ThrowIfNullOrWhiteSpace( path );

		var segments = path
			.Replace( '\\', '/' )
			.Split( '/', StringSplitOptions.RemoveEmptyEntries );

		if ( segments.Length == 0 )
			throw new ArgumentException( "Archive path cannot be empty.", nameof( path ) );
		if ( segments.Any( segment => segment == "." || segment == ".." ) )
			throw new ArgumentException( $"Archive path '{path}' contains invalid traversal segments.", nameof( path ) );

		return string.Join( '\\', segments );
	}

	private static List<string> EnumerateArchiveEntriesFromDirectory( string sourceDirectory )
	{
		var entries = new List<string>();
		AppendDirectoryEntries( sourceDirectory, "", entries );
		return entries;
	}

	private static void AppendDirectoryEntries( string diskDirectory, string archiveDirectory, List<string> entries )
	{
		foreach ( var filePath in Directory.GetFiles( diskDirectory ) )
			entries.Add( CombineArchivePath( archiveDirectory, Path.GetFileName( filePath ) ) );

		foreach ( var subDirectory in Directory.GetDirectories( diskDirectory ) )
		{
			string childDirectoryName = Path.GetFileName( subDirectory );
			AppendDirectoryEntries( subDirectory, CombineArchivePath( archiveDirectory, childDirectoryName ), entries );
		}
	}

	private static string CombineArchivePath( string directory, string name )
	{
		if ( string.IsNullOrEmpty( directory ) )
			return NormalizeInternalPath( name );

		return NormalizeInternalPath( directory + '\\' + name );
	}

	private static List<string> BuildSerializedNames( IReadOnlyList<NormalizedEntry> entries )
	{
		var serializedNames = new List<string>( entries.Count );
		string currentSubdirectory = "";

		foreach ( var entry in entries )
		{
			int separatorIndex = entry.InternalPath.LastIndexOf( '\\' );
			string subdirectory = separatorIndex >= 0 ? entry.InternalPath[..separatorIndex] : "";
			string fileName = separatorIndex >= 0 ? entry.InternalPath[(separatorIndex + 1)..] : entry.InternalPath;

			if ( string.IsNullOrEmpty( subdirectory ) )
			{
				if ( currentSubdirectory.Length != 0 )
					throw new InvalidOperationException( $"Root entry '{entry.InternalPath}' cannot be written after subdirectory entries in DWFB format." );

				serializedNames.Add( fileName );
				continue;
			}

			if ( subdirectory.Equals( currentSubdirectory, StringComparison.OrdinalIgnoreCase ) )
			{
				serializedNames.Add( fileName );
				continue;
			}

			currentSubdirectory = subdirectory;
			serializedNames.Add( entry.InternalPath );
		}

		return serializedNames;
	}
	private sealed record NormalizedEntry(
		string InternalPath,
		byte[] Data,
		uint ExtraMetadata,
		uint? PreferredCompressionFlag,
		byte[]? PreferredStoredData,
		int? PreferredDecompressedSize );
	private readonly record struct EntryHint(
		uint ExtraMetadata,
		uint PreferredCompressionFlag,
		byte[] StoredData,
		byte[]? DecodedData,
		int PreferredDecompressedSize );
	private readonly record struct PackedEntry( uint CompressionFlag, int DecompressedSize, byte[] StoredData );

	private static PackedEntry PackData( byte[] data, uint? preferredCompressionFlag, byte[]? preferredStoredData, int? preferredDecompressedSize )
	{
		if ( preferredStoredData is not null )
			return new PackedEntry( preferredCompressionFlag ?? 0, preferredDecompressedSize ?? 0, preferredStoredData );

		if ( data.Length == 0 )
			return new PackedEntry( 0, 0, Array.Empty<byte>() );

		if ( preferredCompressionFlag == 0 )
			return new PackedEntry( 0, 0, data );

		byte[] compressed = CompressRefPack( data );
		if ( preferredCompressionFlag == 4 )
			return new PackedEntry( 4, data.Length, compressed );

		if ( compressed.Length >= data.Length )
			return new PackedEntry( 0, 0, data );

		return new PackedEntry( 4, data.Length, compressed );
	}

	private static byte[] CompressRefPack( byte[] data )
	{
		using var output = new MemoryStream();
		var encoder = new AuroraRefPack
		{
			Options = AuroraRefPack.OptionFlags.Default
		};
		var settings = new AuroraCompressionSettings( 10, 12, AuroraCompresionStrategy.CompatibilityMode );
		encoder.Compress( data, output, settings );
		return output.ToArray();
	}

	private static uint ComputeDirectPackMetadata( string internalPath )
	{
		uint hash = 2166136261;
		foreach ( byte value in Encoding.ASCII.GetBytes( internalPath.ToLowerInvariant() ) )
		{
			hash ^= value;
			hash *= 16777619;
		}

		return 990 + (hash % 7311);
	}

	private static Dictionary<string, EntryHint> LoadNearbyEntryHints( string sourceDirectory )
	{
		var hints = new Dictionary<string, EntryHint>( StringComparer.OrdinalIgnoreCase );
		foreach ( var candidatePath in EnumerateHintWadCandidates( sourceDirectory ) )
		{
			foreach ( var (internalPath, hint) in ReadEntryHintsFromWad( candidatePath ) )
				hints.TryAdd( internalPath, hint );
		}

		return hints;
	}

	private static IEnumerable<string> EnumerateHintWadCandidates( string sourceDirectory )
	{
		string folderName = Path.GetFileName( Path.TrimEndingDirectorySeparator( sourceDirectory ) );
		string? parentDirectory = Path.GetDirectoryName( Path.TrimEndingDirectorySeparator( sourceDirectory ) );
		if ( string.IsNullOrWhiteSpace( folderName ) || string.IsNullOrWhiteSpace( parentDirectory ) )
			yield break;

		string[] candidateNames =
		{
			folderName + ".wad.og",
			folderName + ".WAD.og",
			folderName + ".wad.original",
			folderName + ".WAD.original",
			folderName + "_original.wad",
			folderName + "_original.WAD",
			folderName + ".original.wad",
			folderName + ".original.WAD",
			folderName + ".wad",
			folderName + ".WAD",
		};

		foreach ( var candidateName in candidateNames )
		{
			string candidatePath = Path.Combine( parentDirectory, candidateName );
			if ( File.Exists( candidatePath ) )
				yield return candidatePath;
		}
	}

	private static Dictionary<string, EntryHint> ReadEntryHintsFromWad( string wadPath )
	{
		byte[] buffer = File.ReadAllBytes( wadPath );
		if ( buffer.Length < HeaderSize || BitConverter.ToUInt32( buffer, 0 ) != WadMagic )
			return new Dictionary<string, EntryHint>( StringComparer.OrdinalIgnoreCase );

		int fileCount = BitConverter.ToInt32( buffer, 0x48 );
		string currentSubdirectory = "";
		var hints = new Dictionary<string, EntryHint>( StringComparer.OrdinalIgnoreCase );

		for ( int index = 0; index < fileCount; index++ )
		{
			int entryOffset = HeaderSize + index * EntrySize;
			uint extraMetadata = BitConverter.ToUInt32( buffer, entryOffset + 0x00 );
			int nameOffset = BitConverter.ToInt32( buffer, entryOffset + 0x04 );
			int nameLength = BitConverter.ToInt32( buffer, entryOffset + 0x08 );
			int dataOffset = BitConverter.ToInt32( buffer, entryOffset + 0x0C );
			int storedSize = BitConverter.ToInt32( buffer, entryOffset + 0x10 );
			uint compressionFlag = BitConverter.ToUInt32( buffer, entryOffset + 0x14 );
			int decompressedSize = BitConverter.ToInt32( buffer, entryOffset + 0x18 );

			string storedName = Encoding.ASCII
				.GetString( buffer, nameOffset, nameLength )
				.TrimEnd( '\0' );
			string effectiveName;
			if ( storedName.Contains( '\\' ) )
			{
				currentSubdirectory = storedName[..storedName.LastIndexOf( '\\' )];
				effectiveName = storedName;
			}
			else
			{
				effectiveName = string.IsNullOrEmpty( currentSubdirectory )
					? storedName
					: currentSubdirectory + '\\' + storedName;
			}

			byte[] storedData = new byte[storedSize];
			Buffer.BlockCopy( buffer, dataOffset, storedData, 0, storedSize );
			byte[]? decodedData = TryDecodeHintData( storedData, compressionFlag );

			hints[NormalizeInternalPath( effectiveName )] = new EntryHint(
				extraMetadata,
				compressionFlag,
				storedData,
				decodedData,
				decompressedSize );
		}

		return hints;
	}

	private static byte[]? TryDecodeHintData( byte[] storedData, uint compressionFlag )
	{
		try
		{
			return compressionFlag == 4
				? new Refpack( storedData ).Decompress().ToArray()
				: storedData;
		}
		catch
		{
			return null;
		}
	}
}
