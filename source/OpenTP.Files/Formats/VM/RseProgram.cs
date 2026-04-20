using System.Collections.ObjectModel;

namespace OpenTP;

public sealed class RseProgram
{
	private readonly Dictionary<int, int> _instructionIndexByWordOffset;

	private RseProgram( RseFile source, RseInstruction[] instructions, Dictionary<int, int> instructionIndexByWordOffset )
	{
		Source = source;
		Instructions = Array.AsReadOnly( instructions );
		_instructionIndexByWordOffset = instructionIndexByWordOffset;
	}

	public RseFile Source { get; }

	public ReadOnlyCollection<RseInstruction> Instructions { get; }

	public static RseProgram Decode( RseFile file )
	{
		ArgumentNullException.ThrowIfNull( file );

		var instructions = new List<RseInstruction>();
		var instructionIndexByWordOffset = new Dictionary<int, int>();
		var words = file.Words;

		int i = 0;
		while ( i < words.Length )
		{
			uint word = words[i];
			if ( !RseFile.IsOpcodeWord( word ) )
			{
				i++;
				continue;
			}

			int opcodeValue = RseFile.WordValue( word );
			var operands = new List<RseOperand>();
			int wordOffset = i;
			i++;

			while ( i < words.Length && !RseFile.IsOpcodeWord( words[i] ) )
			{
				operands.Add( RseOperand.FromWord( words[i] ) );
				i++;
			}

			var instruction = new RseInstruction( (RseOpcode)opcodeValue, operands.ToArray(), wordOffset );
			instructionIndexByWordOffset[wordOffset] = instructions.Count;
			instructions.Add( instruction );
		}

		return new RseProgram( file, instructions.ToArray(), instructionIndexByWordOffset );
	}

	public bool TryGetInstructionIndexForWordOffset( int wordOffset, out int instructionIndex )
		=> _instructionIndexByWordOffset.TryGetValue( wordOffset, out instructionIndex );

	public int GetInstructionIndexForWordOffset( int wordOffset )
	{
		if ( TryGetInstructionIndexForWordOffset( wordOffset, out int instructionIndex ) )
			return instructionIndex;

		return Math.Clamp( wordOffset, 0, Instructions.Count - 1 );
	}
}
