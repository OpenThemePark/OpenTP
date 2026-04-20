namespace OpenTP.Files.Tests;

public sealed class RseFileTests
{
	[Fact]
	public void Parse_reads_header_and_variable_names()
	{
		var file = RseTestData.BuildFile(
			[
				RseTestData.Opcode( RseOpcode.NAME ),
				RseTestData.String( 0 ),
				RseTestData.Opcode( RseOpcode.END ),
			],
			variableCount: 2,
			stackSize: 4,
			limboSize: 5,
			bounceSize: 6,
			walkSize: 7,
			strings: [ "Test Script", "VAR_COMMAND", "VAR_STATUS" ] );

		Assert.Equal( 2, file.VariableCount );
		Assert.Equal( 4, file.StackSize );
		Assert.Equal( 5, file.LimboSize );
		Assert.Equal( 6, file.BounceSize );
		Assert.Equal( 7, file.WalkSize );
		Assert.Equal( new[] { "Test Script", "VAR_COMMAND", "VAR_STATUS" }, file.Strings );
		Assert.Equal( new[] { "VAR_COMMAND", "VAR_STATUS" }, file.VariableNames );
	}

	[Fact]
	public void Decode_preserves_operand_kinds_and_branch_targets()
	{
		var file = RseTestData.BuildFile(
			[
				RseTestData.Opcode( RseOpcode.COPY ),
				RseTestData.Variable( 0 ),
				RseTestData.Literal( -1 ),
				RseTestData.Opcode( RseOpcode.BRANCH ),
				RseTestData.Address( 0 ),
				RseTestData.Opcode( RseOpcode.END ),
			],
			variableCount: 1,
			strings: [ "Loop Script", "VAR_COUNT" ] );

		var program = RseProgram.Decode( file );

		Assert.Equal( 3, program.Instructions.Count );
		Assert.Equal( RseOperandKind.Variable, program.Instructions[0].Operands[0].Kind );
		Assert.Equal( RseOperandKind.Literal, program.Instructions[0].Operands[1].Kind );
		Assert.Equal( -1, program.Instructions[0].Operands[1].Value );
		Assert.Equal( RseOperandKind.Address, program.Instructions[1].Operands[0].Kind );
		Assert.True( program.TryGetInstructionIndexForWordOffset( 0, out int instructionIndex ) );
		Assert.Equal( 0, instructionIndex );
	}
}
