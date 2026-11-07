using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideRandomCoreTests
{
    private static readonly JsonElement Corpus = JsonSerializer.Deserialize<JsonElement>(NativeCorpus);

    public static IEnumerable<object[]> Seeds => Corpus.GetProperty("cases").EnumerateArray()
        .Select(c => new object[] { c.GetProperty("seed").GetUInt32() });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void NextMatchesOriginalThunkStateAndSignedReturn(uint seed)
    {
        var expected = Corpus.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("seed").GetUInt32() == seed);
        uint state = seed;
        int count = 0;
        foreach (var step in expected.GetProperty("steps").EnumerateArray())
        {
            Assert.Equal(step.GetProperty("output").GetInt32(), FlyingRideRandomCore.Next(ref state));
            Assert.Equal(step.GetProperty("state").GetUInt32(), state);
            count++;
        }
        Assert.Equal(16, count);
    }

    [Fact]
    public void InterleavedRawContextsMatchBothNativeCellsAfterEveryCall()
    {
        // Two map cells demonstrate the ECX contract, NOT independent ride RNGs.
        uint[] states = Corpus.GetProperty("interleavedSeeds").EnumerateArray()
            .Select(s => s.GetUInt32()).ToArray();
        int count = 0;
        foreach (var step in Corpus.GetProperty("interleaved").EnumerateArray())
        {
            int context = step.GetProperty("context").GetInt32();
            Assert.Equal(step.GetProperty("output").GetInt32(), FlyingRideRandomCore.Next(ref states[context]));
            Assert.Equal(step.GetProperty("states").EnumerateArray().Select(s => s.GetUInt32()), states);
            count++;
        }
        Assert.Equal(32, count);
    }

    [Theory]
    [InlineData(0x25d60fe5u, 0u, 0)]
    [InlineData(0x30eeafe5u, 1u, 1)]
    [InlineData(0x21696720u, 0x7fffffffu, int.MaxValue)]
    [InlineData(0x2b625fe5u, 0x80000000u, int.MinValue)]
    [InlineData(0x26f5b720u, 0xffffffffu, 1)]
    public void StoredRotationPrecedesSignedAbsoluteAndDoesNotStoreAbsolute(uint seed, uint expectedState, int expectedOutput)
    {
        uint state = seed;
        Assert.Equal(expectedOutput, FlyingRideRandomCore.Next(ref state));
        Assert.Equal(expectedState, state);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void SeedCopiesAllBitsWithoutAdvancingAndCanRestoreSequence(uint seed)
    {
        uint state = 0x12345678u;
        FlyingRideRandomCore.Seed(ref state, seed);
        Assert.Equal(seed, state);
        int first = FlyingRideRandomCore.Next(ref state);
        FlyingRideRandomCore.Next(ref state);
        FlyingRideRandomCore.Next(ref state);
        FlyingRideRandomCore.Seed(ref state, seed);
        Assert.Equal(seed, state);
        Assert.Equal(first, FlyingRideRandomCore.Next(ref state));
        var expected = Corpus.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("seed").GetUInt32() == seed)
            .GetProperty("steps")[0];
        Assert.Equal(expected.GetProperty("output").GetInt32(), first);
        Assert.Equal(expected.GetProperty("state").GetUInt32(), state);
    }

    [Fact]
    public void TwoServiceDelegatesSharingOneCellConsumeOneOrderedStream()
    {
        var expected = Corpus.GetProperty("cases")[1];
        uint state = expected.GetProperty("seed").GetUInt32();
        Func<int> tour = () => FlyingRideRandomCore.Next(ref state);
        Func<int> otherSimulation = () => FlyingRideRandomCore.Next(ref state);
        int index = 0;
        foreach (var step in expected.GetProperty("steps").EnumerateArray())
        {
            int result = (index++ % 3 == 0 ? tour : otherSimulation)();
            Assert.Equal(step.GetProperty("output").GetInt32(), result);
            Assert.Equal(step.GetProperty("state").GetUInt32(), state);
        }
        Assert.Equal(16, index);
    }

    // BEGIN NATIVE RANDOM CORPUS
    private const string NativeCorpus = """
{
  "sha256": "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",
  "offset": 2009916,
  "cases": [
    {"seed": 0, "steps": [
      {"state": 2600067959, "output": 1694899337, "intermediate": 1013904223},
      {"state": 1398215423, "output": 1398215423, "intermediate": 3797936746},
      {"state": 579871388, "output": 579871388, "intermediate": 72582226},
      {"state": 3932055094, "output": 362912202, "intermediate": 3435584843},
      {"state": 1089329613, "output": 1089329613, "intermediate": 3141117981},
      {"state": 2252640893, "output": 2042326403, "intermediate": 2454696136},
      {"state": 2378527721, "output": 1916439575, "intermediate": 2927440312},
      {"state": 1638099757, "output": 1638099757, "intermediate": 1835379764},
      {"state": 2504404642, "output": 1790562654, "intermediate": 3319026344},
      {"state": 3972705070, "output": 322262226, "intermediate": 1432739225},
      {"state": 3316503391, "output": 978463905, "intermediate": 3127638197},
      {"state": 1234265612, "output": 1234265612, "intermediate": 750881074},
      {"state": 1340011823, "output": 1340011823, "intermediate": 3735415291},
      {"state": 101748809, "output": 101748809, "intermediate": 302588098},
      {"state": 3902922530, "output": 392044766, "intermediate": 1004821780},
      {"state": 2697637638, "output": 1597329658, "intermediate": 1440797721}
    ]},
    {"seed": 1, "steps": [
      {"state": 3412190274, "output": 882777022, "intermediate": 1015568748},
      {"state": 3050233438, "output": 1244733858, "intermediate": 3687569081},
      {"state": 2435636669, "output": 1859330627, "intermediate": 2612507173},
      {"state": 532749348, "output": 532749348, "intermediate": 595887096},
      {"state": 3382464445, "output": 912502851, "intermediate": 2314713395},
      {"state": 1875137738, "output": 1875137738, "intermediate": 2325302776},
      {"state": 3976943437, "output": 318023859, "intermediate": 1793703329},
      {"state": 2185398912, "output": 2109568384, "intermediate": 1364201544},
      {"state": 3741260791, "output": 553706505, "intermediate": 3816750047},
      {"state": 1196916022, "output": 1196916022, "intermediate": 4020685034},
      {"state": 2565836878, "output": 1729130418, "intermediate": 4060730141},
      {"state": 3668729266, "output": 626238030, "intermediate": 2343983957},
      {"state": 189355829, "output": 189355829, "intermediate": 719757673},
      {"state": 4169425059, "output": 125542237, "intermediate": 2350153488},
      {"state": 1831881886, "output": 1831881886, "intermediate": 160681382},
      {"state": 1529614014, "output": 1529614014, "intermediate": 2178403173}
    ]},
    {"seed": 2147483646, "steps": [
      {"state": 976085473, "output": 976085473, "intermediate": 3158058821},
      {"state": 2388934112, "output": 1906033184, "intermediate": 2277249484},
      {"state": 3187382378, "output": 1107584918, "intermediate": 1930254271},
      {"state": 1711807055, "output": 1711807055, "intermediate": 55176385},
      {"state": 454146134, "output": 454146134, "intermediate": 923452258},
      {"state": 2649579884, "output": 1645387412, "intermediate": 2888668093},
      {"state": 1859833551, "output": 1859833551, "intermediate": 1507454427},
      {"state": 1863446855, "output": 1863446855, "intermediate": 1042869730},
      {"state": 4023694155, "output": 271273141, "intermediate": 2523495930},
      {"state": 2171953143, "output": 2123014153, "intermediate": 2885611566},
      {"state": 3881276929, "output": 413690367, "intermediate": 4072684778},
      {"state": 3143908855, "output": 1151058441, "intermediate": 2277439340},
      {"state": 391508652, "output": 391508652, "intermediate": 3193275114},
      {"state": 1893395014, "output": 1893395014, "intermediate": 1565052443},
      {"state": 3882388949, "output": 412578347, "intermediate": 297450733},
      {"state": 696514672, "output": 696514672, "intermediate": 2131625264}
    ]},
    {"seed": 2147483647, "steps": [
      {"state": 1788207788, "output": 1788207788, "intermediate": 3159723346},
      {"state": 4040952127, "output": 254015169, "intermediate": 2166881819},
      {"state": 747656076, "output": 747656076, "intermediate": 175211922},
      {"state": 3420016071, "output": 874951225, "intermediate": 699988347},
      {"state": 2211847969, "output": 2083119327, "intermediate": 3286511738},
      {"state": 1885489013, "output": 1885489013, "intermediate": 1223601676},
      {"state": 2457903761, "output": 1837063535, "intermediate": 340931152},
      {"state": 3588648751, "output": 706318545, "intermediate": 3454401212},
      {"state": 2518034482, "output": 1776932814, "intermediate": 3305525954},
      {"state": 1330439079, "output": 1330439079, "intermediate": 2624907753},
      {"state": 1724975824, "output": 1724975824, "intermediate": 559549658},
      {"state": 4286475610, "output": 8491686, "intermediate": 3450560495},
      {"state": 3884587442, "output": 410379854, "intermediate": 1127636209},
      {"state": 1800157321, "output": 1800157321, "intermediate": 2266049897},
      {"state": 1118083499, "output": 1118083499, "intermediate": 2469750868},
      {"state": 410103231, "output": 410103231, "intermediate": 901243662}
    ]},
    {"seed": 2147483648, "steps": [
      {"state": 2600330103, "output": 1694637193, "intermediate": 3161387871},
      {"state": 1398002847, "output": 1398002847, "intermediate": 2056514154},
      {"state": 3415543672, "output": 879423624, "intermediate": 2716801394},
      {"state": 1673252628, "output": 1673252628, "intermediate": 2044890231},
      {"state": 2065355635, "output": 2065355635, "intermediate": 1517186915},
      {"state": 297179700, "output": 297179700, "intermediate": 3544613430},
      {"state": 2070988, "output": 2070988, "intermediate": 4080631811},
      {"state": 1440666088, "output": 1440666088, "intermediate": 3661433531},
      {"state": 1631518800, "output": 1631518800, "intermediate": 3758754855},
      {"state": 3145364622, "output": 1149602674, "intermediate": 1318180719},
      {"state": 2494525355, "output": 1800441941, "intermediate": 3992285845},
      {"state": 141868102, "output": 141868102, "intermediate": 2542321934},
      {"state": 929857971, "output": 929857971, "intermediate": 2419484397},
      {"state": 3686242510, "output": 608724786, "intermediate": 4078558070},
      {"state": 1319878158, "output": 1319878158, "intermediate": 2009188821},
      {"state": 1890173433, "output": 1890173433, "intermediate": 943664661}
    ]},
    {"seed": 4294967294, "steps": [
      {"state": 975823329, "output": 975823329, "intermediate": 1010575173},
      {"state": 2389146688, "output": 1905820608, "intermediate": 4018672076},
      {"state": 352234382, "output": 352234382, "intermediate": 3581002399},
      {"state": 3970708657, "output": 324258639, "intermediate": 2257993109},
      {"state": 853547945, "output": 853547945, "intermediate": 58009180},
      {"state": 2275836597, "output": 2019130699, "intermediate": 3495342324},
      {"state": 2759974181, "output": 1534993115, "intermediate": 1000649872},
      {"state": 1644654087, "output": 1644654087, "intermediate": 3988843584},
      {"state": 2648136362, "output": 1646830934, "intermediate": 3948237754},
      {"state": 1343178946, "output": 1343178946, "intermediate": 3910683137},
      {"state": 2311846183, "output": 1983121113, "intermediate": 2133127481},
      {"state": 584494841, "output": 584494841, "intermediate": 3588170842},
      {"state": 1613040368, "output": 1613040368, "intermediate": 2707295236},
      {"state": 209686753, "output": 209686753, "intermediate": 4061929871},
      {"state": 2791752927, "output": 1503214369, "intermediate": 3634099404},
      {"state": 1704386294, "output": 1704386294, "intermediate": 3688811698}
    ]},
    {"seed": 4294967295, "steps": [
      {"state": 1787945644, "output": 1787945644, "intermediate": 1012239698},
      {"state": 4041164703, "output": 253802593, "intermediate": 3908304411},
      {"state": 2207475375, "output": 2087491921, "intermediate": 1825960050},
      {"state": 571828063, "output": 571828063, "intermediate": 2901140546},
      {"state": 1771354080, "output": 1771354080, "intermediate": 2533100850},
      {"state": 1308522748, "output": 1308522748, "intermediate": 3474950591},
      {"state": 22755676, "output": 22755676, "intermediate": 1730904107},
      {"state": 676988732, "output": 676988732, "intermediate": 1088914699},
      {"state": 3411994105, "output": 882973191, "intermediate": 3703519595},
      {"state": 3089541526, "output": 1205425770, "intermediate": 3576878852},
      {"state": 2683071722, "output": 1611895574, "intermediate": 2375898109},
      {"state": 3121188221, "output": 1173779075, "intermediate": 833599297},
      {"state": 2244113407, "output": 2050853889, "intermediate": 1317007544},
      {"state": 2325130091, "output": 1969837205, "intermediate": 3580719442},
      {"state": 1315987114, "output": 1315987114, "intermediate": 198527438},
      {"state": 4027179947, "output": 267787349, "intermediate": 1014332929}
    ]},
    {"seed": 634785765, "steps": [
      {"state": 0, "output": 0, "intermediate": 0},
      {"state": 2600067959, "output": 1694899337, "intermediate": 1013904223},
      {"state": 1398215423, "output": 1398215423, "intermediate": 3797936746},
      {"state": 579871388, "output": 579871388, "intermediate": 72582226},
      {"state": 3932055094, "output": 362912202, "intermediate": 3435584843},
      {"state": 1089329613, "output": 1089329613, "intermediate": 3141117981},
      {"state": 2252640893, "output": 2042326403, "intermediate": 2454696136},
      {"state": 2378527721, "output": 1916439575, "intermediate": 2927440312},
      {"state": 1638099757, "output": 1638099757, "intermediate": 1835379764},
      {"state": 2504404642, "output": 1790562654, "intermediate": 3319026344},
      {"state": 3972705070, "output": 322262226, "intermediate": 1432739225},
      {"state": 3316503391, "output": 978463905, "intermediate": 3127638197},
      {"state": 1234265612, "output": 1234265612, "intermediate": 750881074},
      {"state": 1340011823, "output": 1340011823, "intermediate": 3735415291},
      {"state": 101748809, "output": 101748809, "intermediate": 302588098},
      {"state": 3902922530, "output": 392044766, "intermediate": 1004821780}
    ]},
    {"seed": 820948965, "steps": [
      {"state": 1, "output": 1, "intermediate": 8192},
      {"state": 3412190274, "output": 882777022, "intermediate": 1015568748},
      {"state": 3050233438, "output": 1244733858, "intermediate": 3687569081},
      {"state": 2435636669, "output": 1859330627, "intermediate": 2612507173},
      {"state": 532749348, "output": 532749348, "intermediate": 595887096},
      {"state": 3382464445, "output": 912502851, "intermediate": 2314713395},
      {"state": 1875137738, "output": 1875137738, "intermediate": 2325302776},
      {"state": 3976943437, "output": 318023859, "intermediate": 1793703329},
      {"state": 2185398912, "output": 2109568384, "intermediate": 1364201544},
      {"state": 3741260791, "output": 553706505, "intermediate": 3816750047},
      {"state": 1196916022, "output": 1196916022, "intermediate": 4020685034},
      {"state": 2565836878, "output": 1729130418, "intermediate": 4060730141},
      {"state": 3668729266, "output": 626238030, "intermediate": 2343983957},
      {"state": 189355829, "output": 189355829, "intermediate": 719757673},
      {"state": 4169425059, "output": 125542237, "intermediate": 2350153488},
      {"state": 1831881886, "output": 1831881886, "intermediate": 160681382}
    ]},
    {"seed": 560555808, "steps": [
      {"state": 2147483647, "output": 2147483647, "intermediate": 4294963199},
      {"state": 1788207788, "output": 1788207788, "intermediate": 3159723346},
      {"state": 4040952127, "output": 254015169, "intermediate": 2166881819},
      {"state": 747656076, "output": 747656076, "intermediate": 175211922},
      {"state": 3420016071, "output": 874951225, "intermediate": 699988347},
      {"state": 2211847969, "output": 2083119327, "intermediate": 3286511738},
      {"state": 1885489013, "output": 1885489013, "intermediate": 1223601676},
      {"state": 2457903761, "output": 1837063535, "intermediate": 340931152},
      {"state": 3588648751, "output": 706318545, "intermediate": 3454401212},
      {"state": 2518034482, "output": 1776932814, "intermediate": 3305525954},
      {"state": 1330439079, "output": 1330439079, "intermediate": 2624907753},
      {"state": 1724975824, "output": 1724975824, "intermediate": 559549658},
      {"state": 4286475610, "output": 8491686, "intermediate": 3450560495},
      {"state": 3884587442, "output": 410379854, "intermediate": 1127636209},
      {"state": 1800157321, "output": 1800157321, "intermediate": 2266049897},
      {"state": 1118083499, "output": 1118083499, "intermediate": 2469750868}
    ]},
    {"seed": 727867365, "steps": [
      {"state": 2147483648, "output": -2147483648, "intermediate": 4096},
      {"state": 2600330103, "output": 1694637193, "intermediate": 3161387871},
      {"state": 1398002847, "output": 1398002847, "intermediate": 2056514154},
      {"state": 3415543672, "output": 879423624, "intermediate": 2716801394},
      {"state": 1673252628, "output": 1673252628, "intermediate": 2044890231},
      {"state": 2065355635, "output": 2065355635, "intermediate": 1517186915},
      {"state": 297179700, "output": 297179700, "intermediate": 3544613430},
      {"state": 2070988, "output": 2070988, "intermediate": 4080631811},
      {"state": 1440666088, "output": 1440666088, "intermediate": 3661433531},
      {"state": 1631518800, "output": 1631518800, "intermediate": 3758754855},
      {"state": 3145364622, "output": 1149602674, "intermediate": 1318180719},
      {"state": 2494525355, "output": 1800441941, "intermediate": 3992285845},
      {"state": 141868102, "output": 141868102, "intermediate": 2542321934},
      {"state": 929857971, "output": 929857971, "intermediate": 2419484397},
      {"state": 3686242510, "output": 608724786, "intermediate": 4078558070},
      {"state": 1319878158, "output": 1319878158, "intermediate": 2009188821}
    ]},
    {"seed": 653637408, "steps": [
      {"state": 4294967295, "output": 1, "intermediate": 4294967295},
      {"state": 1787945644, "output": 1787945644, "intermediate": 1012239698},
      {"state": 4041164703, "output": 253802593, "intermediate": 3908304411},
      {"state": 2207475375, "output": 2087491921, "intermediate": 1825960050},
      {"state": 571828063, "output": 571828063, "intermediate": 2901140546},
      {"state": 1771354080, "output": 1771354080, "intermediate": 2533100850},
      {"state": 1308522748, "output": 1308522748, "intermediate": 3474950591},
      {"state": 22755676, "output": 22755676, "intermediate": 1730904107},
      {"state": 676988732, "output": 676988732, "intermediate": 1088914699},
      {"state": 3411994105, "output": 882973191, "intermediate": 3703519595},
      {"state": 3089541526, "output": 1205425770, "intermediate": 3576878852},
      {"state": 2683071722, "output": 1611895574, "intermediate": 2375898109},
      {"state": 3121188221, "output": 1173779075, "intermediate": 833599297},
      {"state": 2244113407, "output": 2050853889, "intermediate": 1317007544},
      {"state": 2325130091, "output": 1969837205, "intermediate": 3580719442},
      {"state": 1315987114, "output": 1315987114, "intermediate": 198527438}
    ]}
  ],
  "interleavedSeeds": [727867365, 4294967295],
  "interleaved": [
    {"context": 0, "state": 2147483648, "output": -2147483648, "intermediate": 4096, "states": [2147483648, 4294967295]},
    {"context": 1, "state": 1787945644, "output": 1787945644, "intermediate": 1012239698, "states": [2147483648, 1787945644]},
    {"context": 0, "state": 2600330103, "output": 1694637193, "intermediate": 3161387871, "states": [2600330103, 1787945644]},
    {"context": 0, "state": 1398002847, "output": 1398002847, "intermediate": 2056514154, "states": [1398002847, 1787945644]},
    {"context": 1, "state": 4041164703, "output": 253802593, "intermediate": 3908304411, "states": [1398002847, 4041164703]},
    {"context": 1, "state": 2207475375, "output": 2087491921, "intermediate": 1825960050, "states": [1398002847, 2207475375]},
    {"context": 0, "state": 3415543672, "output": 879423624, "intermediate": 2716801394, "states": [3415543672, 2207475375]},
    {"context": 1, "state": 571828063, "output": 571828063, "intermediate": 2901140546, "states": [3415543672, 571828063]},
    {"context": 0, "state": 1673252628, "output": 1673252628, "intermediate": 2044890231, "states": [1673252628, 571828063]},
    {"context": 1, "state": 1771354080, "output": 1771354080, "intermediate": 2533100850, "states": [1673252628, 1771354080]},
    {"context": 0, "state": 2065355635, "output": 2065355635, "intermediate": 1517186915, "states": [2065355635, 1771354080]},
    {"context": 0, "state": 297179700, "output": 297179700, "intermediate": 3544613430, "states": [297179700, 1771354080]},
    {"context": 1, "state": 1308522748, "output": 1308522748, "intermediate": 3474950591, "states": [297179700, 1308522748]},
    {"context": 1, "state": 22755676, "output": 22755676, "intermediate": 1730904107, "states": [297179700, 22755676]},
    {"context": 0, "state": 2070988, "output": 2070988, "intermediate": 4080631811, "states": [2070988, 22755676]},
    {"context": 1, "state": 676988732, "output": 676988732, "intermediate": 1088914699, "states": [2070988, 676988732]},
    {"context": 0, "state": 1440666088, "output": 1440666088, "intermediate": 3661433531, "states": [1440666088, 676988732]},
    {"context": 1, "state": 3411994105, "output": 882973191, "intermediate": 3703519595, "states": [1440666088, 3411994105]},
    {"context": 0, "state": 1631518800, "output": 1631518800, "intermediate": 3758754855, "states": [1631518800, 3411994105]},
    {"context": 0, "state": 3145364622, "output": 1149602674, "intermediate": 1318180719, "states": [3145364622, 3411994105]},
    {"context": 1, "state": 3089541526, "output": 1205425770, "intermediate": 3576878852, "states": [3145364622, 3089541526]},
    {"context": 1, "state": 2683071722, "output": 1611895574, "intermediate": 2375898109, "states": [3145364622, 2683071722]},
    {"context": 0, "state": 2494525355, "output": 1800441941, "intermediate": 3992285845, "states": [2494525355, 2683071722]},
    {"context": 1, "state": 3121188221, "output": 1173779075, "intermediate": 833599297, "states": [2494525355, 3121188221]},
    {"context": 0, "state": 141868102, "output": 141868102, "intermediate": 2542321934, "states": [141868102, 3121188221]},
    {"context": 1, "state": 2244113407, "output": 2050853889, "intermediate": 1317007544, "states": [141868102, 2244113407]},
    {"context": 0, "state": 929857971, "output": 929857971, "intermediate": 2419484397, "states": [929857971, 2244113407]},
    {"context": 0, "state": 3686242510, "output": 608724786, "intermediate": 4078558070, "states": [3686242510, 2244113407]},
    {"context": 1, "state": 2325130091, "output": 1969837205, "intermediate": 3580719442, "states": [3686242510, 2325130091]},
    {"context": 1, "state": 1315987114, "output": 1315987114, "intermediate": 198527438, "states": [3686242510, 1315987114]},
    {"context": 0, "state": 1319878158, "output": 1319878158, "intermediate": 2009188821, "states": [1319878158, 1315987114]},
    {"context": 1, "state": 4027179947, "output": 267787349, "intermediate": 1014332929, "states": [1319878158, 4027179947]}
  ]
}
""";
    // END NATIVE RANDOM CORPUS
}
