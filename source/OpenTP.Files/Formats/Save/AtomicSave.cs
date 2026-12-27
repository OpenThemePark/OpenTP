namespace OpenTP;

/// <summary>Publish only a complete file. A failed write never truncates the previous park.</summary>
public static class AtomicSave
{
	public static void Write( string path, Action<Stream> write )
	{
		string directory = Path.GetDirectoryName( Path.GetFullPath( path ) )!;
		Directory.CreateDirectory( directory );
		string temporary = Path.Combine( directory, $".{Guid.NewGuid():N}.tmp" );
		try
		{
			using ( var stream = new FileStream( temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None ) )
			{
				write( stream );
				stream.Flush( flushToDisk: true );
			}
			File.Move( temporary, path, overwrite: true );
		}
		finally
		{
			try { File.Delete( temporary ); }
			catch ( IOException ) { }
			catch ( UnauthorizedAccessException ) { }
		}
	}
}
