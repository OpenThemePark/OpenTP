using System.Text.Json;
using OpenTP.Simulation.FlyingRides;

namespace OpenTP.Files.Tests;

public sealed class RseNativeClockRandomCoreTests
{
    // Literal observations of SHA-bound original instructions, not a managed/model golden.
    private const string NativeGoldens = """
{
  "sha256": "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",
  "rows": [
    {"family":"RAND","words":["8000001c","40000000","00000000"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000001"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000005"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[2,456,789],"result":2,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00007fff"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[3652,456,789],"result":3652,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00008000"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[29514,456,789],"result":29514,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","0000ffff"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":74565,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":{"eip":"0x6a8c93","error":"Unhandled CPU exception (UC_ERR_EXCEPTION)"}},
    {"family":"RAND","words":["8000001c","40000000","00010000"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","40000001"],"seed":0,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2600067959,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000000"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000001"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[1,456,789],"result":1,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000005"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[5,456,789],"result":5,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00007fff"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[3551,456,789],"result":3551,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00008000"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[17021,456,789],"result":17021,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","0000ffff"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":74565,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":{"eip":"0x6a8c93","error":"Unhandled CPU exception (UC_ERR_EXCEPTION)"}},
    {"family":"RAND","words":["8000001c","40000000","00010000"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","40000001"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[1,456,789],"result":1,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000000"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000001"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000005"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[4,456,789],"result":4,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00007fff"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00008000"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[1,456,789],"result":1,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","0000ffff"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":74565,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":{"eip":"0x6a8c93","error":"Unhandled CPU exception (UC_ERR_EXCEPTION)"}},
    {"family":"RAND","words":["8000001c","40000000","00010000"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","40000001"],"seed":727867365,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":2147483648,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000000"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000001"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000005"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00007fff"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00008000"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","0000ffff"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":74565,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":{"eip":"0x6a8c93","error":"Unhandled CPU exception (UC_ERR_EXCEPTION)"}},
    {"family":"RAND","words":["8000001c","40000000","00010000"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","40000001"],"seed":653637408,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":4294967295,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000000"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000001"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00000005"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[2,456,789],"result":2,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00007fff"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[29014,456,789],"result":29014,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","00008000"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[23528,456,789],"result":23528,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","0000ffff"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":74565,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":{"eip":"0x6a8c93","error":"Unhandled CPU exception (UC_ERR_EXCEPTION)"}},
    {"family":"RAND","words":["8000001c","40000000","00010000"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND","words":["8000001c","40000000","40000001"],"seed":4294967295,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":3,"rng_state_after":1787945644,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND-destination","words":["8000001c","40000000","00000005"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[5,456,789],"result":5,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"RAND-destination","words":["8000001c","00000000","00000005"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":5,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","000001f4"],"seed":1,"clock":1000,"deadline_before":0,"deadline_after":1500,"variables_before":[123,500,789],"variables_after":[123,500,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","40000001"],"seed":1,"clock":1000,"deadline_before":0,"deadline_after":1500,"variables_before":[123,500,789],"variables_after":[123,500,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","ffffffff"],"seed":1,"clock":1000,"deadline_before":0,"deadline_after":999,"variables_before":[123,-1,789],"variables_after":[123,-1,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","40000001"],"seed":1,"clock":1000,"deadline_before":0,"deadline_after":999,"variables_before":[123,-1,789],"variables_after":[123,-1,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","00000020"],"seed":1,"clock":2147483632,"deadline_before":0,"deadline_after":-2147483632,"variables_before":[123,32,789],"variables_after":[123,32,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":2147483632,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","40000001"],"seed":1,"clock":2147483632,"deadline_before":0,"deadline_after":-2147483632,"variables_before":[123,32,789],"variables_after":[123,32,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":2147483632,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","00000020"],"seed":1,"clock":-16,"deadline_before":0,"deadline_after":16,"variables_before":[123,32,789],"variables_after":[123,32,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":-16,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"SETTIMER","words":["8000005f","40000001"],"seed":1,"clock":-16,"deadline_before":0,"deadline_after":16,"variables_before":[123,32,789],"variables_after":[123,32,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":-16,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","40000000"],"seed":1,"clock":1000,"deadline_before":1500,"deadline_after":1500,"variables_before":[123,456,789],"variables_after":[500,456,789],"result":500,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","00000007"],"seed":1,"clock":1000,"deadline_before":1500,"deadline_after":1500,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":500,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","40000000"],"seed":1,"clock":1500,"deadline_before":1500,"deadline_after":1500,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":2,"rng_state_after":1,"calls":[{"clock":1500,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","00000007"],"seed":1,"clock":1500,"deadline_before":1500,"deadline_after":1500,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":0,"pc":2,"rng_state_after":1,"calls":[{"clock":1500,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","40000000"],"seed":1,"clock":1600,"deadline_before":1500,"deadline_after":1500,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":2,"rng_state_after":1,"calls":[{"clock":1600,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","00000007"],"seed":1,"clock":1600,"deadline_before":1500,"deadline_after":1500,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":0,"pc":2,"rng_state_after":1,"calls":[{"clock":1600,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","40000000"],"seed":1,"clock":2147483632,"deadline_before":-2147483632,"deadline_after":-2147483632,"variables_before":[123,456,789],"variables_after":[32,456,789],"result":32,"pc":2,"rng_state_after":1,"calls":[{"clock":2147483632,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","00000007"],"seed":1,"clock":2147483632,"deadline_before":-2147483632,"deadline_after":-2147483632,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":32,"pc":2,"rng_state_after":1,"calls":[{"clock":2147483632,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","40000000"],"seed":1,"clock":-16,"deadline_before":16,"deadline_after":16,"variables_before":[123,456,789],"variables_after":[32,456,789],"result":32,"pc":2,"rng_state_after":1,"calls":[{"clock":-16,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","00000007"],"seed":1,"clock":-16,"deadline_before":16,"deadline_after":16,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":32,"pc":2,"rng_state_after":1,"calls":[{"clock":-16,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","40000000"],"seed":1,"clock":-2147483648,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[0,456,789],"result":0,"pc":2,"rng_state_after":1,"calls":[{"clock":-2147483648,"ecx":"0x00a03bc0"}],"fault":null},
    {"family":"GETTIMER","words":["80000060","00000007"],"seed":1,"clock":-2147483648,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":0,"pc":2,"rng_state_after":1,"calls":[{"clock":-2147483648,"ecx":"0x00a03bc0"}],"fault":null}
  ],
  "extra_rows": [
    {"name":"SETTIMER-cached-duration","options":{"clock":1000,"mutation":{"variable1":999,"deadline":888}},"words":["8000005f","40000001"],"seed":1,"clock":1000,"deadline_before":0,"deadline_after":1456,"variables_before":[123,456,789],"variables_after":[123,999,789],"result":74565,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"name":"GETTIMER-reload-deadline","options":{"clock":1000,"deadline":1500,"mutation":{"deadline":1700,"word1":7}},"words":["80000060","40000000"],"seed":1,"clock":1000,"deadline_before":1500,"deadline_after":1700,"variables_before":[123,456,789],"variables_after":[700,456,789],"result":700,"pc":2,"rng_state_after":1,"calls":[{"clock":1000,"ecx":"0x00a03bc0"}],"fault":null},
    {"name":"RAND-cached-raw-words","options":{"mutation":{"word1":7,"word2":65535,"variable1":999}},"words":["8000001c","40000000","00000005"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[5,999,789],"result":5,"pc":3,"rng_state_after":3412190274,"calls":[{"rng_map":"0x2000000"}],"fault":null},
    {"name":"GETTIME-cached-destination","options":{"clock":-123,"mutation":{"word1":7}},"words":["80000007","40000000"],"seed":1,"clock":-123,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[-123,456,789],"result":-123,"pc":2,"rng_state_after":1,"calls":[{"clock":-123,"ecx":"0x00a03bc0"}],"fault":null},
    {"name":"GETTIME-untagged","options":{"clock":2147483647},"words":["80000007","00000007"],"seed":1,"clock":2147483647,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[123,456,789],"result":2147483647,"pc":2,"rng_state_after":1,"calls":[{"clock":2147483647,"ecx":"0x00a03bc0"}],"fault":null},
    {"name":"RAND-logical-shift","options":{"forced_random":-2147483648},"words":["8000001c","40000000","00000005"],"seed":1,"clock":0,"deadline_before":0,"deadline_after":0,"variables_before":[123,456,789],"variables_after":[4,456,789],"result":4,"pc":3,"rng_state_after":1,"calls":[{"rng_map":"0x2000000"}],"fault":null}
  ]
}
""";

    public static IEnumerable<object[]> RandRows() => Rows("RAND", "RAND-destination");
    public static IEnumerable<object[]> SetTimerRows() => Rows("SETTIMER");
    public static IEnumerable<object[]> GetTimerRows() => Rows("GETTIMER");
    private static IEnumerable<object[]> Rows(params string[] families)
    {
        using var document = JsonDocument.Parse(NativeGoldens);
        int index = 0;
        foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
        {
            if (families.Contains(row.GetProperty("family").GetString()))
                yield return new object[] { index, row.GetRawText() };
            index++;
        }
    }

    [Theory]
    [MemberData(nameof(RandRows))]
    public void Rand_matches_original_dispatcher_including_five_post_draw_faults(int index, string json)
    {
        Assert.InRange(index, 0, 41);
        Replay(json);
    }

    [Theory]
    [MemberData(nameof(SetTimerRows))]
    public void SetTimer_matches_original_single_operand_dispatcher(int index, string json)
    {
        Assert.InRange(index, 42, 49);
        Replay(json);
    }

    [Theory]
    [MemberData(nameof(GetTimerRows))]
    public void GetTimer_matches_original_single_destination_dispatcher(int index, string json)
    {
        Assert.InRange(index, 50, 61);
        Replay(json);
    }

    public static IEnumerable<object[]> ExtraRows()
    {
        using var document = JsonDocument.Parse(NativeGoldens);
        foreach (var row in document.RootElement.GetProperty("extra_rows").EnumerateArray())
            yield return new object[] { row.GetProperty("name").GetString()!, row.GetRawText() };
    }

    [Theory]
    [MemberData(nameof(ExtraRows))]
    public void Additional_original_instruction_mutation_and_GetTime_probes(string name, string json)
    {
        Assert.NotEmpty(name);
        Replay(json);
    }

    [Fact]
    public void Corpus_identity_and_counts_are_the_retained_original_observations()
    {
        using var document = JsonDocument.Parse(NativeGoldens);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",
            document.RootElement.GetProperty("sha256").GetString());
        var rows = document.RootElement.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(62, rows.Length);
        Assert.Equal(5, rows.Count(r => r.GetProperty("fault").ValueKind != JsonValueKind.Null));
        Assert.Equal(6, document.RootElement.GetProperty("extra_rows").GetArrayLength());
    }

    [Fact]
    public void Two_contexts_share_real_map_rng_and_clock_but_not_deadlines()
    {
        int now = 1000;
        var rng = new FlyingRideMapRandomState(1);
        var core = new RseNativeClockRandomCore(() => now, rng.Next);
        var first = new RseNativeClockRandomContext();
        var second = new RseNativeClockRandomContext();
        Assert.Equal(0, first.Deadline);
        Assert.Equal(0, first.Result);
        core.SetTimer(first, 500, _ => throw new Exception("immediate must not read variables"));
        core.SetTimer(second, 200, _ => throw new Exception("immediate must not read variables"));
        // Original-instruction chained draws in shared-rng-chain.json (not a second RNG model).
        core.Rand(first, 7, 5, (_, _) => throw new Exception("untagged destination"));
        Assert.Equal(5, first.Result);
        Assert.Equal(3412190274u, rng.State);
        core.Rand(second, 7, 5, (_, _) => throw new Exception("untagged destination"));
        Assert.Equal(3, second.Result);
        Assert.Equal(3050233438u, rng.State);
        now = 1250;
        core.GetTimer(first, 7, (_, _) => throw new Exception("untagged destination"));
        core.GetTimer(second, 7, (_, _) => throw new Exception("untagged destination"));
        Assert.Equal(250, first.Result);
        Assert.Equal(0, second.Result);
        Assert.Equal(1500, first.Deadline);
        Assert.Equal(1200, second.Deadline);
        core.SetTimer(first, 30, _ => throw new Exception());
        Assert.Equal(1280, first.Deadline); // replace, not accumulate or a timer dictionary
        Assert.Equal(250, first.Result); // SETTIMER does not publish
        Assert.Equal(1200, second.Deadline);
        core.GetTime(second, 7, (_, _) => throw new Exception());
        Assert.Equal(1250, second.Result);
    }

    [Fact]
    public void Result_publication_precedes_a_failing_destination_write()
    {
        var events = new List<string>();
        var rng = new FlyingRideMapRandomState(1);
        var context = new RseNativeClockRandomContext(_ => events.Add("result"));
        var core = new RseNativeClockRandomCore(() => throw new Exception("RAND must not read clock"),
            () => { events.Add("rng"); return rng.Next(); });
        Assert.Throws<InvalidOperationException>(() => core.Rand(context, 0x40000000u, 5,
            (_, value) => { events.Add("write"); Assert.Equal(5, context.Result); throw new InvalidOperationException(); }));
        Assert.Equal(new[] { "rng", "result", "write" }, events);
        Assert.Equal(5, context.Result);
        Assert.Equal(3412190274u, rng.State);
    }

    [Fact]
    public void Scalar_read_failure_prevents_clock_call_and_deadline_write()
    {
        var context = new RseNativeClockRandomContext { Deadline = 777, Result = 33 };
        var core = new RseNativeClockRandomCore(() => throw new Exception("must not reach clock"), () => throw new Exception());
        Assert.Throws<InvalidOperationException>(() => core.SetTimer(context, 0x40000001u,
            _ => throw new InvalidOperationException()));
        Assert.Equal(777, context.Deadline);
        Assert.Equal(33, context.Result);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(95)]
    [InlineData(96)]
    public void Clock_failure_does_not_publish_or_store(int opcode)
    {
        var context = new RseNativeClockRandomContext { Deadline = 777, Result = 33 };
        var core = new RseNativeClockRandomCore(() => throw new InvalidOperationException(), () => throw new Exception());
        Action<int, int> write = (_, _) => throw new Exception("must not reach destination");
        Assert.Throws<InvalidOperationException>(() =>
        {
            if (opcode == 7) core.GetTime(context, 0x40000000u, write);
            else if (opcode == 95) core.SetTimer(context, 5, _ => throw new Exception());
            else core.GetTimer(context, 0x40000000u, write);
        });
        Assert.Equal(777, context.Deadline);
        Assert.Equal(33, context.Result);
    }

    [Fact]
    public void Services_are_explicit_mandatory_dependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new RseNativeClockRandomCore(null!, () => 0));
        Assert.Throws<ArgumentNullException>(() => new RseNativeClockRandomCore(() => 0, null!));
    }

    private static void Replay(string json)
    {
        using var document = JsonDocument.Parse(json);
        var row = document.RootElement;
        var words = row.GetProperty("words").EnumerateArray().Select(w => Convert.ToUInt32(w.GetString(), 16)).ToArray();
        uint opcode = words[0] & 0xff;
        uint originalDestination = words[1];
        var variables = row.GetProperty("variables_before").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        var rng = new FlyingRideMapRandomState(row.GetProperty("seed").GetUInt32());
        var events = new List<string>();
        var context = new RseNativeClockRandomContext(value => events.Add("result"))
        {
            Result = 0x12345,
            Deadline = row.GetProperty("deadline_before").GetInt32()
        };
        events.Clear();
        void MutateAtService()
        {
            if (!row.TryGetProperty("options", out var options) ||
                !options.TryGetProperty("mutation", out var mutation)) return;
            foreach (var item in mutation.EnumerateObject())
            {
                if (item.Name == "deadline") context.Deadline = item.Value.GetInt32();
                else if (item.Name.StartsWith("variable", StringComparison.Ordinal))
                    variables[int.Parse(item.Name[8..])] = item.Value.GetInt32();
                else if (item.Name.StartsWith("word", StringComparison.Ordinal))
                    words[int.Parse(item.Name[4..])] = item.Value.GetUInt32();
                else throw new InvalidOperationException(item.Name);
            }
        }
        var core = new RseNativeClockRandomCore(
            () => { events.Add("clock"); MutateAtService(); return row.GetProperty("clock").GetInt32(); },
            () =>
            {
                events.Add("rng");
                MutateAtService();
                return row.TryGetProperty("options", out var options) && options.TryGetProperty("forced_random", out var forced)
                    ? forced.GetInt32() : rng.Next();
            });
        Action<int, int> write = (slot, value) =>
        {
            Assert.Equal(value, context.Result); // result precedes destination callback
            events.Add("write");
            variables[slot] = value;
        };
        Action execute = () =>
        {
            switch (words[0] & 0xff)
            {
                case 28: core.Rand(context, words[1], words[2], write); break;
                case 95: core.SetTimer(context, words[1], (Func<int, int>)(slot => variables[slot])); break;
                case 96: core.GetTimer(context, words[1], write); break;
                case 7: core.GetTime(context, words[1], write); break;
                default: throw new InvalidOperationException();
            }
        };
        bool fault = row.GetProperty("fault").ValueKind != JsonValueKind.Null;
        if (fault)
        {
            Assert.Equal("0x6a8c93", row.GetProperty("fault").GetProperty("eip").GetString());
            Assert.Throws<DivideByZeroException>(execute);
        }
        else execute();
        Assert.Equal(row.GetProperty("variables_after").EnumerateArray().Select(v => v.GetInt32()), variables);
        Assert.Equal(row.GetProperty("result").GetInt32(), context.Result);
        Assert.Equal(row.GetProperty("deadline_after").GetInt32(), context.Deadline);
        Assert.Equal(row.GetProperty("rng_state_after").GetUInt32(), rng.State);
        var expected = row.GetProperty("calls").EnumerateArray()
            .Select(call => call.TryGetProperty("clock", out _) ? "clock" : "rng").ToList();
        if (!fault && opcode != 95)
        {
            expected.Add("result");
            if ((originalDestination & 0xff000000u) == 0x40000000u) expected.Add("write");
        }
        Assert.Equal(expected, events);
    }
}
