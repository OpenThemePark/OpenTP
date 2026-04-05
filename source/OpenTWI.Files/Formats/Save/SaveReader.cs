using System.Text;

namespace OpenTPW;

public class SaveReader : BaseFormat
{
	private TpwsSaveFile? _save;
	public byte[] buffer = Array.Empty<byte>();

	public SaveReader( string path )
	{
		using var fileStream = File.OpenRead( path );
		ReadFromStream( fileStream );
	}

	public SaveReader( Stream stream )
	{
		ReadFromStream( stream );
	}
	public void Dispose()
	{
	}

	protected override void ReadFromStream( Stream stream )
	{
		_save = new TpwsSaveFile( stream );
		buffer = _save.RawData;
	}

	public byte[] ReadFile()
	{
		if ( _save == null )
			throw new InvalidOperationException( "No save file has been loaded." );

		return _save.DecompressedData;
	}

	/// <summary>
	/// Converts the save file from byte array to a "readable" string
	/// (removes all null entries after string conversion)
	/// </summary>
	/// <returns></returns>
	public string FileToString()
	{
		var output = ReadFile();
		return Encoding.ASCII.GetString( output ).Replace( "\0", string.Empty );
	}
}
