namespace OpenTP;

/// <summary>
/// Opt-in opcode-53 host extension. The shared VM forwards tokens without
/// assuming TOUR command semantics or enabling a simulation by default.
/// </summary>
public interface IRseTourRuntimeHost
{
    void ExecuteTour(RseTourOperands operands);
}

/// <summary>
/// Synchronous TOUR operand access. Reads remain lazy: a result written by
/// the host is visible to later reads in the same call. Raw words preserve
/// native command/tag inspection without resolving every operand eagerly.
/// </summary>
public sealed class RseTourOperands
{
    private readonly ReadOnlyMemory<uint> _words;
    private readonly Func<int, int> _read;
    private readonly Action<int, int> _write;
    private readonly Func<int> _readResult;
    private readonly Action<int> _writeResult;

    internal RseTourOperands(ReadOnlyMemory<uint> words, Func<int, int> read, Action<int, int> write,
        Func<int> readResult, Action<int> writeResult)
    {
        _words = words;
        _read = read;
        _write = write;
        _readResult = readResult;
        _writeResult = writeResult;
    }

    public int Count => _words.Length;
    /// <summary>Native context +48 condition/result register; publishing updates VM branch flags.</summary>
    public int Result { get => _readResult(); set => _writeResult(value); }
    public uint GetRawWord(int index) => _words.Span[index];
    public int Read(int index) => _read(index);
    public void Write(int index, int value) => _write(index, value);
}
