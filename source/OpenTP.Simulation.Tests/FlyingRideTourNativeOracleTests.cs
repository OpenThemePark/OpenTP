using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideTourNativeOracleTests
{
    private static void Apply(FlyingRideIslandState island, JsonElement writes)
    {
        foreach (var cell in writes.EnumerateArray())
            BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(cell[0].GetInt32(), 4), cell[1].GetInt32());
    }

    private static FlyingRideIslandState CreateImage(JsonElement definition)
    {
        var island = new FlyingRideIslandState();
        int fill = definition.GetProperty("fill").GetInt32();
        for (int i = 0; i < island.Image.Length; i++) island.Image[i] = unchecked((byte)(i * 37 + fill));
        Apply(island, definition.GetProperty("initial"));
        return island;
    }

    private static void VerifyImage(string name, FlyingRideIslandState island, byte[] before, JsonElement writes, string digest)
    {
        foreach (var cell in writes.EnumerateArray())
            BinaryPrimitives.WriteInt32LittleEndian(before.AsSpan(cell[0].GetInt32(), 4), cell[1].GetInt32());
        Assert.True(before.SequenceEqual(island.Image.ToArray()), $"{name}: full post-image differs");
        Assert.True(Convert.ToHexString(SHA256.HashData(island.Image)).ToLowerInvariant() == digest, $"{name}: original post-image digest differs");
    }

    [Theory]
    [InlineData("push")]
    [InlineData("pop")]
    [InlineData("remove")]
    [InlineData("active")]
    [InlineData("mode")]
    public void MatchesOriginalInstructionsFullImageReturnAndOrderedEngineCalls(string operation)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "FlyingRideTourOracle.json")));
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", document.RootElement.GetProperty("source_sha256").GetString());
        Assert.Equal("tour", document.RootElement.GetProperty("family").GetString());
        Assert.Equal(2, document.RootElement.GetProperty("schema").GetInt32());
        int count = 0;
        foreach (var test in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (test.GetProperty("operation").GetString() != operation) continue;
            count++;
            string name = test.GetProperty("name").GetString()!;
            var island = CreateImage(test);
            byte[] before = island.Image.ToArray();
            FlyingRideIslandState? replacement = null;
            if (test.TryGetProperty("resolve_mutation", out var mutation) && mutation.TryGetProperty("replacement", out var definition))
                replacement = CreateImage(definition);
            byte[]? replacementBefore = replacement?.Image.ToArray();
            var table = new FlyingRideIslandTable();
            int index = test.GetProperty("owner_index").GetInt32();
            bool present = index > 0 && index < 100 && test.GetProperty("present").GetBoolean();
            if (present) table[index] = island;
            int argument = test.GetProperty("argument").GetInt32();
            var engine = new Engine(test, table, index, island, replacement);
            int result = 0;
            var fault = Record.Exception(() =>
            {
                switch (operation)
                {
                    case "push": result = FlyingRideTourCore.Push(table, index, argument, engine); break;
                    case "pop": result = FlyingRideTourCore.Pop(table, index, engine); break;
                    case "remove": result = FlyingRideTourCore.Remove(table, index, engine); break;
                    case "active": FlyingRideTourCore.SetActive(table, index, argument); break;
                    case "mode": FlyingRideTourCore.SetMode(table, index, argument, engine); break;
                    default: throw new InvalidOperationException(operation);
                }
            });
            if (test.TryGetProperty("expected_exception", out var expectedFault))
            {
                Assert.Equal("IDIVOverflow", expectedFault.GetString());
                Assert.IsType<OverflowException>(fault);
                Assert.Equal(operation switch { "push" => "006b5dc9", "pop" => "006b5ae6", _ => "006b5c26" }, test.GetProperty("exception_address").GetString());
            }
            else Assert.True(fault is null, $"{name}: unexpected exception: {fault}");
            VerifyImage(name, island, before, test.GetProperty("expected_writes"), test.GetProperty("expected_sha256").GetString()!);
            if (replacement is not null)
            {
                VerifyImage(name + " replacement", replacement, replacementBefore!, test.GetProperty("replacement_expected_writes"), test.GetProperty("replacement_expected_sha256").GetString()!);
                Assert.Same(replacement, table[index]);
            }
            else if (present) Assert.Same(island, table[index]);
            Assert.Equal(test.GetProperty("expected_calls").EnumerateArray().Select(x => x.GetString()), engine.Calls);
            if (test.TryGetProperty("expected_return", out var returned)) Assert.True(returned.GetInt32() == result, $"{name}: return differs");
        }
        Assert.Equal(operation is "push" or "pop" or "remove" ? 312 : 192, count);
    }

    [Fact]
    public void FixtureCoversEveryQueueSlotWithSuccessfulAttachmentsMutationsAndNativeDivideOverflow()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "FlyingRideTourOracle.json")));
        var cases = document.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.Equal(1320, cases.Length);
        foreach (string operation in new[] { "push", "pop", "remove" })
        {
            var queue = cases.Where(c => c.GetProperty("operation").GetString() == operation).ToArray();
            Assert.Equal(312, queue.Length);
            Assert.Equal(Enumerable.Range(0, 20), queue.Where(c => c.GetProperty("expected_calls").EnumerateArray()
                .Any(call => call.GetString()!.StartsWith(operation == "push" ? "attach:" : "detach:")))
                .Select(c => c.GetProperty("slot").GetInt32()).Distinct().OrderBy(x => x));
            Assert.Equal(80, queue.Count(c => c.TryGetProperty("resolve_mutation", out _)));
            Assert.Equal(20, queue.Count(c => c.TryGetProperty("expected_exception", out var fault) && fault.GetString() == "IDIVOverflow"));
            foreach (string scenario in new[] { "successful-attachment", "selected-only", "replace-only", "replace-and-selected", "replace-and-selected-no-attachment", "idiv-overflow" })
                Assert.Equal(Enumerable.Range(0, 20), queue.Where(c => c.TryGetProperty("scenario", out var value) && value.GetString() == scenario)
                    .Select(c => c.GetProperty("slot").GetInt32()).OrderBy(x => x));
        }
    }

    private sealed class Engine(JsonElement test, FlyingRideIslandTable table, int index, FlyingRideIslandState selected, FlyingRideIslandState? replacement) : IFlyingRideTourEnvironment
    {
        public List<string> Calls { get; } = new();
        public int NextRandom() { Calls.Add("rng"); return test.GetProperty("rng").GetInt32(); }
        public int ResolveAttachment(int asset, int category, int ordinal)
        {
            Calls.Add($"resolve:{asset}:{category}:{ordinal}");
            if (test.TryGetProperty("resolve_mutation", out var mutation))
            {
                Apply(selected, mutation.GetProperty("selected_writes"));
                if (replacement is not null) table[index] = replacement;
            }
            return test.GetProperty("attachment").GetInt32();
        }
        public void Attach(int asset, int attachment, int payload) => Calls.Add($"attach:{asset}:{attachment}:{payload}");
        public void Detach(int asset, int attachment) => Calls.Add($"detach:{asset}:{attachment}");
        public void ReleaseResource(int handle) => Calls.Add($"release:{handle}");
        public int CreateResource(int type, int x, int y, int z, int flags)
        { Calls.Add($"create:{type}:{x}:{y}:{z}:{flags}"); return 99; }
        public void TransitionSlot(int index, int slot, int state, int a, int b) => Calls.Add($"transition:{index}:{slot}:{state}:{a}:{b}");
        public void PlayModeSound(int x, int y, int z) => Calls.Add($"sound:{x}:{y}:{z}");
    }
}
