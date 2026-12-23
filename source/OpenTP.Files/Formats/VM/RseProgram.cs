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

	public static RseProgram Decode( RseFile file ) => Decode( file, nativeMode: false );

	/// <summary>
	/// Native mode admits only proven fixed arities, including raw operand words
	/// whose bit31 is set. Other instructions retain legacy delimiter decoding.
	/// </summary>
	public static RseProgram Decode( RseFile file, bool nativeMode ) => Decode(file, nativeMode, nativeTourMode: false);

    /// <summary>Explicit native TOUR arities; keep legacy optional hosts' delimiter decoding unchanged.</summary>
    public static RseProgram Decode( RseFile file, bool nativeMode, bool nativeTourMode )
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

			// Original handlers: GETTIME 006a75d5, RAND 006a8c47,
			// SETTIMER 006ab2c8, GETTIMER 006ab2f7; WAIT 006a8ac2,
            // WAITABS 006a8b7e; control 006a7426..006a7441 and END;
            // ADD 006a907f (2), SUB 006a751c / DIV 006a91a7 / MOD 006a926f (3);
            // COPY 006a7452 / CMP 006a9358 (2), TEST 006a9313 (1),
            // BRANCH31..35 006a8d5a..006a8ea4 (1).
			int nativeOperandCount = nativeMode ? (RseOpcode)opcodeValue switch
			{
				RseOpcode.TOUR when nativeTourMode => i < words.Length ? NativeTourOperandCount(words[i]) : 1,
				RseOpcode.SPAWNSOUND or RseOpcode.NAME or RseOpcode.GETTIME or RseOpcode.SETTIMER or RseOpcode.GETTIMER
					or RseOpcode.WAIT or RseOpcode.WAITABS or RseOpcode.TEST
                        or RseOpcode.BRANCH or RseOpcode.BRANCH_Z or RseOpcode.BRANCH_NZ
                        or RseOpcode.BRANCH_NV or RseOpcode.BRANCH_PV => 1,
				RseOpcode.CRIT_LOCK or RseOpcode.CRIT_UNLOCK or RseOpcode.ENDSLICE or RseOpcode.END => 0,
				RseOpcode.WAITANIM or RseOpcode.LOOPANIM or RseOpcode.RAND or RseOpcode.ADD or RseOpcode.COPY or RseOpcode.CMP => 2,
                RseOpcode.TRIGANIM or RseOpcode.SUB or RseOpcode.DIV or RseOpcode.MOD => 3,
				_ => -1,
			} : -1;
			if ( nativeOperandCount >= 0 )
			{
				int available = words.Length - i;
				if ( available < nativeOperandCount )
					throw new InvalidDataException( $"Native RSE opcode {(RseOpcode)opcodeValue} at word offset {wordOffset} requires {nativeOperandCount} operand word(s), but only {available} remain." );

				for ( int operand = 0; operand < nativeOperandCount; operand++ )
					operands.Add( RseOperand.FromWord( words[i++] ) );
			}
			else
			{
				// Unknown/unadmitted instructions retain the
				// existing delimiter heuristic in both modes.
				while ( i < words.Length && !RseFile.IsOpcodeWord( words[i] ) )
				{
					operands.Add( RseOperand.FromWord( words[i] ) );
					i++;
				}
			}

			var instruction = new RseInstruction( (RseOpcode)opcodeValue, operands.ToArray(), wordOffset );
			instructionIndexByWordOffset[wordOffset] = instructions.Count;
			instructions.Add( instruction );
		}

		return new RseProgram( file, instructions.ToArray(), instructionIndexByWordOffset );
	}

    // 006ab7c8 selector jump table: 2/6/7/13 and out-of-range consume
    // only the raw selector; all other exact 1..18 consume one more word.
    internal static int NativeTourOperandCount(uint rawSelector) => rawSelector is
        1 or 3 or 4 or 5 or 8 or 9 or 10 or 11 or 12 or 14 or 15 or 16 or 17 or 18 ? 2 : 1;

	public bool TryGetInstructionIndexForWordOffset( int wordOffset, out int instructionIndex )
		=> _instructionIndexByWordOffset.TryGetValue( wordOffset, out instructionIndex );

	public int GetInstructionIndexForWordOffset( int wordOffset )
	{
		if ( TryGetInstructionIndexForWordOffset( wordOffset, out int instructionIndex ) )
			return instructionIndex;

		return Math.Clamp( wordOffset, 0, Instructions.Count - 1 );
	}
}
