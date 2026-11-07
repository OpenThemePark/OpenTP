namespace OpenTP.Files.Tests;

public sealed class RseTourDispatchTests
{
    [Fact]
    public void TourHostReceivesRawTokensAndLazyVariableAccessInInstructionOrder()
    {
        var host = new TourHost();
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(0), RseTestData.Literal(123),
            RseTestData.Opcode(RseOpcode.TOUR), RseTestData.Literal(8), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(1), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 2), host);
        machine.Advance(0);
        Assert.Equal(1, host.Calls);
        Assert.Equal(2, host.Count);
        Assert.Equal(8u, host.RawCommand);
        Assert.Equal(RseTestData.Variable(0), host.RawVariable);
        Assert.Equal(8, host.Command);
        Assert.Equal(123, host.Before);
        Assert.Equal(-42, host.After);
        Assert.Equal(-42, machine.GetVar(0));
        Assert.Equal(-42, machine.GetVar(1));
        Assert.False(machine.IsRunning);
    }

    [Fact]
    public void HostWithoutTourExtensionKeepsLegacyUnsupportedOpcodeBehavior()
    {
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), RseTestData.Literal(1), RseTestData.Literal(0),
            RseTestData.Opcode(RseOpcode.COPY), RseTestData.Variable(0), RseTestData.Literal(77),
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 1));
        machine.Advance(0);
        Assert.Equal(77, machine.GetVar(0));
        Assert.False(machine.IsRunning);
    }

    [Fact]
    public void EachInvocationPreservesItsOwnWordOffsetAcrossSlices()
    {
        var host = new TourHost();
        var machine = new RseMachine(RseTestData.BuildFile([
            RseTestData.Opcode(RseOpcode.TOUR), RseTestData.Literal(8), RseTestData.Variable(0),
            RseTestData.Opcode(RseOpcode.ENDSLICE),
            RseTestData.Opcode(RseOpcode.TOUR), RseTestData.Literal(9), RseTestData.Variable(1),
            RseTestData.Opcode(RseOpcode.END)
        ], variableCount: 2), host);
        machine.SetVar(0, 123);
        machine.SetVar(1, 456);
        machine.Advance(0);
        Assert.Equal(8u, host.RawCommand);
        Assert.Equal(-42, machine.GetVar(0));
        Assert.Equal(456, machine.GetVar(1));
        machine.Advance(0);
        Assert.Equal(2, host.Calls);
        Assert.Equal(9u, host.RawCommand);
        Assert.Equal(RseTestData.Variable(1), host.RawVariable);
        Assert.Equal(456, host.Before);
        Assert.Equal(-42, machine.GetVar(1));
        Assert.False(machine.IsRunning);
    }

    private sealed class TourHost : IRseRuntimeHost, IRseTourRuntimeHost
    {
        public int Calls, Count, Command, Before, After;
        public uint RawCommand, RawVariable;
        public bool IsAnimationBusy => false;
        public void FlushAnimation(int animationId, int channel) { }
        public void LoopAnimation(int animationId, int section, int channel) { }
        public void TriggerAnimation(int animationId, int segment, int direction, int channel) { }
        public void EmitEvent(int eventType, int param, int value, bool isExtended) { }
        public void ExecuteTour(RseTourOperands operands)
        {
            Calls++;
            Count = operands.Count;
            RawCommand = operands.GetRawWord(0);
            RawVariable = operands.GetRawWord(1);
            Command = operands.Read(0);
            Before = operands.Read(1);
            operands.Write(1, -42);
            After = operands.Read(1);
        }
    }
}
