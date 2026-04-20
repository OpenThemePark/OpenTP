namespace OpenTP.Files.Tests;

public sealed class RseCorpusTests
{
	[Theory]
	[InlineData( "extracted/TestScript/Shop.RSE" )]
	[InlineData( "extracted/TestScript/TEST.RSE" )]
	[InlineData( "extracted/Data/levels/arabian/obstacles/Camera/camera.RSE" )]
	[InlineData( "extracted/Data/levels/arabian/features/instal1/instal1.RSE" )]
	public void Decode_handles_repo_corpus_samples( string relativePath )
	{
		string repoRoot = FindRepoRoot();
		string absolutePath = Path.Combine( repoRoot, relativePath.Replace( '/', Path.DirectorySeparatorChar ) );

		using var stream = File.OpenRead( absolutePath );
		var file = new RseFile( stream );
		var program = RseProgram.Decode( file );

		Assert.NotEmpty( program.Instructions );

		foreach ( RseInstruction instruction in program.Instructions )
		{
			foreach ( RseOperand operand in instruction.Operands.Where( operand => operand.Kind == RseOperandKind.Address ) )
			{
				int targetIndex = program.GetInstructionIndexForWordOffset( operand.Value );
				Assert.InRange( targetIndex, 0, program.Instructions.Count - 1 );
			}
		}
	}

	private static string FindRepoRoot()
	{
		var current = new DirectoryInfo( AppContext.BaseDirectory );
		while ( current != null )
		{
			if ( File.Exists( Path.Combine( current.FullName, "CLAUDE.md" ) ) &&
			     Directory.Exists( Path.Combine( current.FullName, "docs" ) ) )
				return current.FullName;

			current = current.Parent;
		}

		throw new DirectoryNotFoundException( "Could not locate repo root from test output directory." );
	}
}
