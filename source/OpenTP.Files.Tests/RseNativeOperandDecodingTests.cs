using System.Reflection;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class RseNativeOperandDecodingTests
{
    [Theory]
    [InlineData(RseOpcode.GETTIME, 0x80000000u)]
    [InlineData(RseOpcode.GETTIME, 0xffffffffu)]
    [InlineData(RseOpcode.RAND, 0x80000000u)]
    [InlineData(RseOpcode.RAND, 0xffffffffu)]
    [InlineData(RseOpcode.SETTIMER, 0x80000000u)]
    [InlineData(RseOpcode.SETTIMER, 0xffffffffu)]
    [InlineData(RseOpcode.GETTIMER, 0x80000000u)]
    [InlineData(RseOpcode.GETTIMER, 0xffffffffu)]
    public void Full_bit31_raw_words_decode_and_execute_native_arity(RseOpcode opcode, uint raw)
    {
        uint[] words = opcode == RseOpcode.RAND
            ? [RseTestData.Opcode(opcode), RseTestData.Variable(0), raw, RseTestData.Opcode(RseOpcode.END)]
            : [RseTestData.Opcode(opcode), raw, RseTestData.Opcode(RseOpcode.END)];
        var bytes = RseTestData.BuildBytes(words, variableCount: 1);
        var snapshot = bytes.ToArray();
        var file = new RseFile(new MemoryStream(bytes, writable: false));
        var program = DecodeNative(file);
        Assert.Equal(2, program.Instructions.Count);
        int arity = opcode == RseOpcode.RAND ? 2 : 1;
        Assert.Equal(arity, program.Instructions[0].Operands.Length);
        Assert.Equal(RseOpcode.END, program.Instructions[1].Opcode);
        Assert.Equal(arity + 1, program.Instructions[1].WordOffset);
        Assert.True(program.TryGetInstructionIndexForWordOffset(arity + 1, out int endIndex));
        Assert.Equal(1, endIndex);
        for (int offset = 1; offset <= arity; offset++)
            Assert.False(program.TryGetInstructionIndexForWordOffset(offset, out _));

        var rng = new FlyingRideMapRandomState(1);
        var calls = new List<string>();
        var services = new RseNativeClockRandomCore(
            () => { calls.Add("clock"); return 1000; },
            () => { calls.Add("rng"); return rng.Next(); });
        var machine = new RseMachine(program, nativeServices: services);
        machine.SetVar(0, 123);
        if (opcode == RseOpcode.RAND && raw == 0xffffffffu)
        {
            Assert.Throws<DivideByZeroException>(() => machine.Advance(0, maxSteps: 1));
            Assert.Equal(123, machine.GetVar(0));
            Assert.Equal(0, Result(machine));
            Assert.True(machine.IsRunning); // fault, not a spurious unknown-opcode halt
        }
        else
        {
            machine.Advance(0, maxSteps: 1);
            Assert.True(machine.IsRunning);
            Assert.Equal(opcode == RseOpcode.RAND ? 0 : 123, machine.GetVar(0));
            Assert.Equal(opcode == RseOpcode.GETTIME ? 1000 : 0, Result(machine));
            if (opcode == RseOpcode.SETTIMER)
                Assert.Equal(raw == 0xffffffffu ? 999 : 1000, Context(machine).Deadline);
            machine.Advance(0, maxSteps: 1);
            Assert.False(machine.IsRunning);
            Assert.Equal(2, machine.InstructionPointer);
        }
        Assert.Equal(new[] { opcode == RseOpcode.RAND ? "rng" : "clock" }, calls);
        Assert.Equal(opcode == RseOpcode.RAND ? 3412190274u : 1u, rng.State);
        Assert.Equal(words, file.Words);
        Assert.Equal(snapshot, bytes);
    }

    [Theory]
    [InlineData(RseOpcode.GETTIME)]
    [InlineData(RseOpcode.RAND)]
    [InlineData(RseOpcode.SETTIMER)]
    [InlineData(RseOpcode.GETTIMER)]
    public void Default_decode_preserves_legacy_opcode_delimiters(RseOpcode opcode)
    {
        var file = RseTestData.BuildFile([RseTestData.Opcode(opcode), RseTestData.Opcode(RseOpcode.END)]);
        var program = RseProgram.Decode(file);
        Assert.Equal(2, program.Instructions.Count);
        Assert.Empty(program.Instructions[0].Operands);
        Assert.Equal(RseOpcode.END, program.Instructions[1].Opcode);
        Assert.Equal(1, program.Instructions[1].WordOffset);
    }

    [Theory]
    [InlineData(RseOpcode.GETTIME, 0)]
    [InlineData(RseOpcode.RAND, 0)]
    [InlineData(RseOpcode.RAND, 1)]
    [InlineData(RseOpcode.SETTIMER, 0)]
    [InlineData(RseOpcode.GETTIMER, 0)]
    public void Truncated_native_arity_fails_explicitly_without_inventing_words(RseOpcode opcode, int available)
    {
        uint[] words = available == 0 ? [RseTestData.Opcode(opcode)]
            : [RseTestData.Opcode(opcode), 0xffffffffu];
        var file = RseTestData.BuildFile(words);
        var error = Assert.Throws<InvalidDataException>(() => RseProgram.Decode(file, nativeMode: true));
        int required = opcode == RseOpcode.RAND ? 2 : 1;
        Assert.Contains(opcode.ToString(), error.Message);
        Assert.Contains("word offset 0", error.Message);
        Assert.Contains($"requires {required}", error.Message);
        Assert.Contains($"only {available}", error.Message);
        Assert.Equal(words, file.Words);
    }

    [Theory]
    [InlineData(RseOpcode.GETTIME, RseOpcode.BRANCH_NV, -3)]
    [InlineData(RseOpcode.RAND, RseOpcode.BRANCH_Z, 0)]
    [InlineData(RseOpcode.SETTIMER, RseOpcode.BRANCH_NV, -7)]
    [InlineData(RseOpcode.GETTIMER, RseOpcode.BRANCH_PV, 500)]
    public void Following_branch_uses_native_result_and_original_word_target(
        RseOpcode opcode, RseOpcode branch, int expectedResult)
    {
        uint[] operands = opcode == RseOpcode.RAND ? [0x80000000u, 0x80000000u]
            : [opcode == RseOpcode.SETTIMER ? 0xffffffffu : 0x80000000u];
        int branchOffset = 3 + operands.Length;
        int endOffset = branchOffset + 5;
        uint[] words = [RseTestData.Opcode(RseOpcode.TEST), RseTestData.Variable(0),
            RseTestData.Opcode(opcode), .. operands,
            RseTestData.Opcode(branch), RseTestData.Address(endOffset),
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(1), 999,
            RseTestData.Opcode(RseOpcode.END)];
        var file = RseTestData.BuildFile(words, variableCount: 2);
        var program = DecodeNative(file);
        Assert.Equal(5, program.Instructions.Count);
        Assert.Equal(branchOffset, program.Instructions[2].WordOffset);
        Assert.Equal(endOffset, program.Instructions[4].WordOffset);
        Assert.Equal(4, program.GetInstructionIndexForWordOffset(endOffset));
        var machine = new RseMachine(program, nativeServices:
            new RseNativeClockRandomCore(() => opcode == RseOpcode.GETTIME ? -3 : 1000, () => 10));
        Context(machine).Deadline = 1500;
        machine.SetVar(0, -7);
        machine.SetVar(1, 42);
        machine.Advance(0);
        Assert.False(machine.IsRunning);
        Assert.Equal(5, machine.InstructionPointer);
        Assert.Equal(expectedResult, Result(machine));
        Assert.Equal(-7, machine.GetVar(0));
        Assert.Equal(42, machine.GetVar(1)); // branch skipped the sentinel COPY
        if (opcode == RseOpcode.SETTIMER) Assert.Equal(999, Context(machine).Deadline);
        Assert.Equal(words, file.Words);
    }

    [Theory]
    [InlineData(0x00000000u, false)]
    [InlineData(0x40000000u, true)]
    [InlineData(0x41000000u, false)]
    [InlineData(0x80000000u, false)]
    [InlineData(0xffffffffu, false)]
    public void GetTime_preserves_raw_destination_tag_and_publishes_result(uint destination, bool writes)
    {
        uint[] words = [RseTestData.Opcode(RseOpcode.GETTIME), destination, RseTestData.Opcode(RseOpcode.END)];
        var file = RseTestData.BuildFile(words, variableCount: 1);
        var machine = new RseMachine(DecodeNative(file), nativeServices: new RseNativeClockRandomCore(() => -123, () => throw new Exception("unexpected RNG")));
        machine.SetVar(0, 55);
        machine.Advance(0);
        Assert.False(machine.IsRunning);
        Assert.Equal(writes ? -123 : 55, machine.GetVar(0));
        Assert.Equal(-123, Result(machine));
        Assert.Equal(words, file.Words);
    }

    [Theory]
    [InlineData(RseOpcode.GETTIME)]
    [InlineData(RseOpcode.RAND)]
    [InlineData(RseOpcode.SETTIMER)]
    [InlineData(RseOpcode.GETTIMER)]
    public void Fixed_arity_does_not_greedily_append_following_nonopcode_words(RseOpcode opcode)
    {
        uint[] operands = opcode == RseOpcode.RAND ? [0x80000000u, 0x80000000u] : [0x80000000u];
        var file = RseTestData.BuildFile([RseTestData.Opcode(opcode), .. operands, 17, 23,
            RseTestData.Opcode(RseOpcode.END)]);
        var program = DecodeNative(file);
        Assert.Equal(2, program.Instructions.Count);
        Assert.Equal(operands.Length, program.Instructions[0].Operands.Length);
        Assert.Equal(operands.Length + 3, program.Instructions[1].WordOffset);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unknown_and_Tour_operands_keep_existing_delimiter_heuristic(bool nativeMode)
    {
        uint[] words = [0x80012345u, 17, RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.TOUR), 17, 42, 0xffffffffu, 99,
            RseTestData.Opcode(RseOpcode.END)];
        var program = RseProgram.Decode(RseTestData.BuildFile(words), nativeMode);
        Assert.Equal(new[] { 0, 3, 6, 8 }, program.Instructions.Select(i => i.WordOffset));
        Assert.Equal(new[] { 2, 2, 1, 0 }, program.Instructions.Select(i => i.Operands.Length));
        Assert.Equal((RseOpcode)0x12345, program.Instructions[0].Opcode);
        Assert.Equal(RseOpcode.TOUR, program.Instructions[1].Opcode);
        Assert.Equal((RseOpcode)0xffffff, program.Instructions[2].Opcode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Legacy_timer_dictionary_operand_shape_is_unchanged_without_native_mode(bool explicitFlag)
    {
        var file = RseTestData.BuildFile([RseTestData.Opcode(RseOpcode.SETTIMER), 3, 7,
            RseTestData.Opcode(RseOpcode.GETTIMER), RseTestData.Variable(0), 3,
            RseTestData.Opcode(RseOpcode.END)], variableCount: 1);
        var program = explicitFlag ? RseProgram.Decode(file, nativeMode: false) : RseProgram.Decode(file);
        Assert.Equal(2, program.Instructions[0].Operands.Length);
        Assert.Equal(2, program.Instructions[1].Operands.Length);
        var machine = new RseMachine(program);
        machine.Advance(0);
        Assert.False(machine.IsRunning);
        Assert.Equal(7, machine.GetVar(0));
    }

    [Fact]
    public void Entire_extracted_rse_corpus_keeps_instruction_and_branch_offsets_in_both_modes()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "extracted"))) root = root.Parent;
        Assert.NotNull(root);
        var paths = Directory.EnumerateFiles(Path.Combine(root.FullName, "extracted"), "*", SearchOption.AllDirectories)
            .Where(p => Path.GetExtension(p).Equals(".rse", StringComparison.OrdinalIgnoreCase)).Order().ToArray();
        Assert.NotEmpty(paths);
        foreach (string path in paths)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var file = new RseFile(new MemoryStream(bytes, writable: false));
            uint[] before = file.Words.ToArray();
            var legacy = RseProgram.Decode(file);
            var native = DecodeNative(file);
            Assert.True(legacy.Instructions.Count == native.Instructions.Count, path);
            for (int i = 0; i < legacy.Instructions.Count; i++)
            {
                var oldInstruction = legacy.Instructions[i];
                var newInstruction = native.Instructions[i];
                Assert.Equal(oldInstruction.Opcode, newInstruction.Opcode);
                Assert.Equal(oldInstruction.WordOffset, newInstruction.WordOffset);
                Assert.Equal(oldInstruction.Operands, newInstruction.Operands);
                Assert.True(native.TryGetInstructionIndexForWordOffset(newInstruction.WordOffset, out int index), path);
                Assert.Equal(i, index);
                foreach (var address in newInstruction.Operands.Where(o => o.Kind == RseOperandKind.Address))
                    Assert.Equal(legacy.GetInstructionIndexForWordOffset(address.Value), native.GetInstructionIndexForWordOffset(address.Value));
            }
            Assert.Equal(before, file.Words);
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
    }

    private static RseProgram DecodeNative(RseFile file) => RseProgram.Decode(file, nativeMode: true);

    private static int Result(RseMachine machine) => (int)typeof(RseMachine)
        .GetField("_conditionResult", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(machine)!;

    private static RseNativeClockRandomContext Context(RseMachine machine) =>
        (RseNativeClockRandomContext)typeof(RseMachine)
            .GetField("_nativeContext", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(machine)!;
}
