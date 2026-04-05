namespace OpenTPW;

public class BaseFormat
{
	/// <summary>
	/// Read the format from a file within the TPW's internal file system,
	/// or from disk when an absolute/real path is supplied.
	/// </summary>
	protected virtual void ReadFromFile( string path )
	{
		if ( File.Exists( path ) )
		{
			using var fileStream = File.OpenRead( path );
			ReadFromStream( fileStream );
			return;
		}

		using var fsStream = FileSystem.OpenRead( path );
		ReadFromStream( fsStream );
	}

	/// <summary>
	/// Read the format from a stream.
	/// </summary>
	protected virtual void ReadFromStream( Stream stream )
	{
	}
}
