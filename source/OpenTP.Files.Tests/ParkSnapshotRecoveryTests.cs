using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenTP.Files.Tests;

public sealed class ParkSnapshotRecoveryTests
{
	[Fact]
	public void InterruptedSerializationKeepsTheImportedParkAndItsSource()
	{
		string root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", ".." ) );
		string asset = Path.Combine( root, "OGData", "save", "users", "2OpenTP", "science", "autosave.TPWS" );
		byte[] original = File.ReadAllBytes( asset );
		string dir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			string source = Path.Combine( dir, "autosave.TPWS" );
			File.WriteAllBytes( source, original );
			var park = TpwsParkReader.Read( new TpwsSaveFile( source ) );
			Assert.Equal( "science", park.Level );
			Assert.Equal( 4866u, park.Turn );
			Assert.Equal( 44909, park.Account.Balance );
			Assert.Equal( 110, park.Paths.Count );
			Assert.Equal( 5, park.Staff.Count );

			string path = Path.ChangeExtension( source, ParkSnapshot.Extension );
			park.WriteTo( path );
			byte[] previous = File.ReadAllBytes( path );
			// VisitorState is written after the park map. Expire the backing document
			// to interrupt the actual ParkSnapshot serializer during replacement.
			park.Turn++;
			using ( var visitors = JsonDocument.Parse( "{}" ) )
				park.VisitorState = visitors.RootElement;
			Assert.ThrowsAny<InvalidOperationException>( () => park.WriteTo( path ) );
			Assert.Equal( previous, File.ReadAllBytes( path ) );
			Assert.Equal( 4866u, ParkSnapshot.FromJson( File.ReadAllText( path ) ).Turn );
			Assert.Empty( Directory.GetFiles( dir, "*.tmp" ) );

			park.VisitorState = null;
			park.WriteTo( path );
			Assert.Equal( 4867u, ParkSnapshot.FromJson( File.ReadAllText( path ) ).Turn );
			Assert.Equal( original, File.ReadAllBytes( source ) );
		}
		finally { Directory.Delete( dir, recursive: true ); }
	}

	[Fact]
	public void UnsupportedFileLeavesBothVersionsIntact()
	{
		string dir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			string path = Path.Combine( dir, "current.otpsave" );
			new ParkSnapshot { Level = "water", Turn = 17 }.WriteTo( path );
			byte[] previous = File.ReadAllBytes( path );
			var future = JsonNode.Parse( previous )!.AsObject();
			future["Version"] = ParkSnapshot.CurrentVersion + 1;
			string other = Path.Combine( dir, "future.otpsave" );
			File.WriteAllText( other, future.ToJsonString() );
			byte[] unsupported = File.ReadAllBytes( other );

			Assert.Throws<InvalidDataException>( () => ParkSnapshot.FromJson( File.ReadAllText( other ) ) );
			Assert.Equal( unsupported, File.ReadAllBytes( other ) );
			Assert.Equal( previous, File.ReadAllBytes( path ) );
			Assert.Equal( 17u, ParkSnapshot.FromJson( File.ReadAllText( path ) ).Turn );
		}
		finally { Directory.Delete( dir, recursive: true ); }
	}
}
