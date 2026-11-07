using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

/// <summary>
/// Golden results are produced by executing the original x86 instructions in
/// tools/flyingride_x86_oracle.py, not by a second hand-written C# algorithm.
/// Planner dependencies are explicit fixture-controlled boundary values.
/// </summary>
public sealed class FlyingRideNativeOracleTests
{
    [Theory]
    [InlineData("orbit")]
    [InlineData("planner")]
    [InlineData("speed")]
    [InlineData("tour-speed")]
    public void MatchesOriginalX86FullImageAndOrderedBoundaryCalls(string operation)
    {
        string fixture = operation is "speed" or "tour-speed" ? "FlyingRideSpeedOracle.json" : "FlyingRideNavigationOracle.json";
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture)));
        int count = 0;
        foreach (JsonElement test in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (test.GetProperty("operation").GetString() != operation) continue;
            count++;
            string name = test.GetProperty("name").GetString()!;
            var island = new FlyingRideIslandState();
            int fill = test.GetProperty("fill").GetInt32();
            for (int i = 0; i < island.Image.Length; i++) island.Image[i] = unchecked((byte)(i * 37 + fill));
            foreach (JsonElement cell in test.GetProperty("initial").EnumerateArray())
                BinaryPrimitives.WriteInt32LittleEndian(island.Image.Slice(cell[0].GetInt32(), 4), cell[1].GetInt32());
            FlyingRideSlotState slot = island.GetSlot(test.GetProperty("slot").GetInt32());
            var calls = new List<string>();
            if (operation == "orbit") FlyingRideNavigationCore.AdvanceOrbitWaypoint(island, slot);
            else if (operation == "planner")
            {
                int[] map = test.GetProperty("map").EnumerateArray().Select(x => x.GetInt32()).ToArray();
                var environment = new ScenarioEnvironment(test, calls);
                FlyingRideNavigationCore.PlanLoiterWaypoint(slot,
                    new(map[0], map[1], map[2], map[3], map[4], map[5]), environment);
            }
            else
            {
                var table = new FlyingRideIslandTable();
                int index = test.GetProperty("owner_index").GetInt32();
                if (index > 0 && index < 100 && test.GetProperty("present").GetBoolean()) table[index] = island;
                if (operation == "speed") FlyingRideControlCore.SetSpeed(table, index, test.GetProperty("speed").GetInt32());
                else FlyingRideControlCore.ApplyDecodedTour8Speed(table, index, test.GetProperty("speed").GetInt32());
            }
            foreach (JsonElement cell in test.GetProperty("expected_writes").EnumerateArray())
            {
                int offset = cell[0].GetInt32();
                int expected = cell[1].GetInt32();
                int actual = BinaryPrimitives.ReadInt32LittleEndian(island.Image.Slice(offset, 4));
                Assert.True(expected == actual, $"{name} island+0x{offset:x}: expected {expected}, actual {actual}");
            }
            string hash = Convert.ToHexString(SHA256.HashData(island.Image)).ToLowerInvariant();
            Assert.True(hash == test.GetProperty("expected_sha256").GetString(), $"{name}: full 0x122c-byte image differs");
            string[] expectedCalls = test.GetProperty("expected_calls").EnumerateArray().Select(x => x.GetString()!).ToArray();
            Assert.True(expectedCalls.SequenceEqual(calls), $"{name}: expected [{string.Join(", ", expectedCalls)}], actual [{string.Join(", ", calls)}]");
        }
        Assert.Equal(operation == "orbit" ? 128 : 256, count);
    }

    private sealed class ScenarioEnvironment(JsonElement test, List<string> calls) : IFlyingRideNavigationEnvironment
    {
        private int costIndex, heightIndex;
        private readonly int[] costs = test.GetProperty("costs").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        private readonly int[] heights = test.GetProperty("heights").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        public int NextRandom() { calls.Add("rng"); return test.GetProperty("rng").GetInt32(); }
        public int GetDistanceCost(int x, int z)
        {
            calls.Add($"cost:{x}:{z}");
            int i = costIndex++;
            return i < costs.Length ? costs[i] : 0;
        }
        public int ReadTerrainHeightTruncated(int x, int z)
        {
            calls.Add($"height:{x}:{z}");
            return heights[heightIndex++ % heights.Length];
        }
    }
}
