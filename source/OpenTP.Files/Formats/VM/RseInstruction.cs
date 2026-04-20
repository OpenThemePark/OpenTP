namespace OpenTP;

public readonly record struct RseInstruction( RseOpcode Opcode, RseOperand[] Operands, int WordOffset );
