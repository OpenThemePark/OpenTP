namespace OpenTP;

public enum RseOperandKind
{
	Literal = 0,
	String = 1,
	Address = 2,
	Variable = 3,
}

public readonly record struct RseOperand( RseOperandKind Kind, int Value )
{
	public static RseOperand FromWord( uint word )
	{
		if ( RseFile.IsVariableWord( word ) )
			return new RseOperand( RseOperandKind.Variable, RseFile.WordValue( word ) );

		return RseFile.ImmediateMode( word ) switch
		{
			1 => new RseOperand( RseOperandKind.String, RseFile.WordValue( word ) ),
			2 => new RseOperand( RseOperandKind.Address, RseFile.WordValue( word ) ),
			_ => new RseOperand( RseOperandKind.Literal, RseFile.LiteralValue( word ) ),
		};
	}
}
