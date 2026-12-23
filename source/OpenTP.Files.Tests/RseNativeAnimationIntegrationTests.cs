using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.Animation;

namespace OpenTP.Files.Tests;

public sealed class RseNativeAnimationIntegrationTests
{
    [Fact]
    public void ActualSectionApplicationConnectsVmRequestAndNextClockBoundary()
    {
        NativeAnimationSectionConnectionFixture.ReplayAll();
    }

    [Fact]
    public void ActualNativeVmDispatchConnectsToRequestCoreAndComparesWholeSharedImage()
    {
        using var stream = new MemoryStream(Convert.FromBase64String(Fixture));
        using var gzip = new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress);
        using var document = JsonDocument.Parse(gzip);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7",document.RootElement.GetProperty("sha256").GetString());
        var rows=document.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.Equal(7,rows.Length);
        Assert.Equal(7,rows.Select(r=>r.GetProperty("name").GetString()).Distinct().Count());
        Assert.Equal(49,rows.Sum(r=>r.GetProperty("operations").GetArrayLength()));
        foreach(var row in rows) Replay(row);
    }

    [Fact]
    public void NativeTriggerAnimationConnectsVmRequestCoreAndSectionApplication()
    {
        using var stream = new MemoryStream(Convert.FromBase64String(Fixture));
        using var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress);
        using var document = JsonDocument.Parse(gzip);
        var row = document.RootElement.GetProperty("cases")[0];
        const uint address = 0x2000000;
        byte[] bytes = new byte[0x10000];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = unchecked((byte)(i * 37 + row.GetProperty("fill").GetInt32()));
        var image = new NativeAnimationRequestImage(address, bytes);
        foreach (var cell in row.GetProperty("writes").EnumerateArray())
            image.Write(address + cell[0].GetUInt32(), cell[1].GetUInt32());

        uint[] words = [0x80000010, 5, 0, 0, 0x80000034];
        uint code = address + 0x7000, contextAddress = address + 0x6000;
        for (int i = 0; i < words.Length; i++) image.Write(code + (uint)i * 4, words[i]);
        image.Write(contextAddress + 0x18, code);
        image.Write(contextAddress + 0x50, (uint)words.Length);
        image.Write(contextAddress + 0x8c, 4);
        image.Write(contextAddress + 0x94, 9);
        image.Write(contextAddress + 0x98, 9);
        image.Write(contextAddress + 0xc0, 50);
        image.Write(contextAddress + 0xc8, 7);

        using var emptyMutations = JsonDocument.Parse("[]");
        var calls = new List<string>();
        var host = new FixtureHost(image, calls, emptyMutations.RootElement.Clone());
        uint now = 1000;
        uint Read(uint pointer) => pointer switch
        {
            0xa327c0 => address,
            0xa327c4 => address + 0x5000,
            _ => image.Read(pointer),
        };
        uint Clock() { calls.Add($"clock:{now}"); return now; }
        var machine = new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words, variableCount: 4), true));
        var context = new RseNativeInstructionContext(contextAddress, Read, image.Write, Clock, true)
        {
            AnimationHost = host,
        };

        machine.ExecuteNativeInstruction(context);

        Assert.Equal(4u, context.Read(0x3c));
        Assert.StartsWith("request:4:", calls[0]);
        Assert.StartsWith("attach:", calls[1]);
        Assert.StartsWith("return:", calls[2]);
        Assert.Equal("clock:1000", calls[3]);
        uint requestDuration = uint.Parse(calls[2]["return:".Length..]);
        uint expectedDuration = unchecked(requestDuration - 300);
        if (unchecked((int)expectedDuration) < 300) expectedDuration = 300;
        Assert.Equal(expectedDuration, context.Read(0x48));
        Assert.Equal(unchecked(now + expectedDuration), context.Read(0xa4));
        Assert.Equal(0xffffu, context.Read(0xa8));
        uint state = image.Read(address + 0x10);
        Assert.Equal(5u, image.Read(state + 4));
        Assert.Equal(0u, image.Read(state + 8));
    }

    private static void Replay(JsonElement row)
    {
        const uint address=0x2000000;
        byte[] bytes=new byte[0x10000];
        for(int i=0;i<bytes.Length;i++) bytes[i]=unchecked((byte)(i*37+row.GetProperty("fill").GetInt32()));
        var image=new NativeAnimationRequestImage(address,bytes);
        foreach(var cell in row.GetProperty("writes").EnumerateArray()) image.Write(address+cell[0].GetUInt32(),cell[1].GetUInt32());
        uint[] words=row.GetProperty("vm_words").EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
        var calls=new List<string>(); uint now=0;
        var host=new FixtureHost(image,calls,row.GetProperty("mutations"));
        var machines=Enumerable.Range(0,2).Select(_=>new RseMachine(RseProgram.Decode(RseTestData.BuildFile(words,variableCount:4),true))).ToArray();
        JsonElement current=default;
        uint Read(uint p)=>p switch { 0xa327c0=>address,0xa327c4=>address+0x5000,_=>image.Read(p) };
        uint Clock() {
            calls.Add($"clock:{now}");
            if(current.TryGetProperty("clock_mutations",out var changes))
                foreach(var cell in changes.EnumerateArray()) image.Write(address+cell[0].GetUInt32(),cell[1].GetUInt32());
            return now;
        }
        var contexts=Enumerable.Range(0,2).Select(i=>new RseNativeInstructionContext(address+0x6000+(uint)i*0x200,Read,image.Write,Clock,true) { AnimationHost=host }).ToArray();
        int index=0;
        foreach(var operation in row.GetProperty("operations").EnumerateArray())
        {
            current=operation;
            now=operation.GetProperty("now").GetUInt32();
            image.Write(address+0xf000,now);
            int selected=operation.GetProperty("context").GetInt32();
            machines[selected].ExecuteNativeInstruction(contexts[selected]);
            var expected=row.GetProperty("observations")[index++];
            Assert.Equal(expected.GetProperty("calls").EnumerateArray().Select(x=>x.GetString()),calls);
            for(int peer=0;peer<2;peer++) Assert.Equal(expected.GetProperty("contexts")[peer].GetString(),Convert.ToHexString(bytes.AsSpan(0x6000+peer*0x200,0xf4)).ToLowerInvariant());
            Assert.True(expected.GetProperty("image_sha256").GetString()==Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),$"{row.GetProperty("name").GetString()} operation {index}: full request/VM image differs");
        }
    }

    // Controlled raw-image service fixture ONLY, not a production animation host.
    private sealed class FixtureHost(NativeAnimationRequestImage image,List<string> calls,JsonElement mutations) : IRseNativeAnimationRuntimeHost
    {
        public void AdmitNativeAnimation(RseNativeInstructionContext context,RseOpcode opcode)
        {
            if(opcode is not (RseOpcode.TRIGANIM or RseOpcode.WAITANIM or RseOpcode.LOOPANIM))
                throw new NotSupportedException("Fixture opcode");
        }
        public uint RequestNativeAnimation(RseNativeInstructionContext context,uint model,int animationId,int sectionIndex,uint flags,uint speedBits,uint channel)
        {
            calls.Add($"request:{context.Read(0x3c)}:{model}:{animationId}:{sectionIndex}:{flags}:{speedBits}:{channel}");
            uint result=NativeAnimationRequestCore.Request(image,model,animationId,sectionIndex,flags,speedBits,channel,
                image.Read(0x200f000),image.Read(0x200f004),(descriptor,resource)=> {
                    calls.Add($"attach:{descriptor}:{resource}");
                    foreach(var cell in mutations.EnumerateArray()) image.Write(0x2000000+cell[0].GetUInt32(),cell[1].GetUInt32());
                });
            calls.Add($"return:{result}");
            return result;
        }
    }

    // CONNECTION_ORACLE_BASE64
    private const string Fixture = "H4sIAAAAAAACA+1d61Idt7J+F35DldSS+uJX2bUrpesJtR2TY5PLPqm8+2mtmSXAQBzHBi9DkwszmpHUN33qFmrNH2c1f+gfzt7864+zcfn27dkbL+dnP/1yna8vr97N8n+fn73LP/WzN2e/5cvri/6/v+S3l9f/vXh7dfXzRc31x352fnZVPvT3v646f2irb9/Oq7P3WqF/uH4T3oSQUowB3vg3Tv/xDlNIATy+cdpCvr7WtuZLiMTx8HYCNx+979e/vH/3RkT0pr69qv/RyvpEKatX767779eHntxn/9D8n/bB+++v+4MUkws39959o5/40b08/FoODm/fD/35nG4CPCTez//p7EJtuTz2XI3Ah8CpMWSqdXiPoaDjlHMdI3oJHQNzbg0G+Ro9IpfiWhrZjxhRuJfQeDSASFjFF2zaGaSYcUgs0rrywrERCJXa1VChJEdJchk9OoGeArG0Cp1cDT4hlexq6tmNEJNQz6Fybx4Cpco+Yy3D+RRyGhyz1D6C59AQmHJtfqAvUUcD5zxaHOJ7DMjcCjQaFXxELOJKankMiFGwSyjcmgOgWMkLltKdS5DjoChSeg+OoSUgklp9R1eCS4myjBq7uK6Di6llqNSr9wFTYZdTzX34GCR1DplrG+ApVPSMuTQ3ks9hYGTJvYXBvkXQkVqLbzgKuJgw8yixyegQImMTKNSq84CxkJNUchsugsROQbi0Do6gJk8opbqeXIaRIon0GtQIWoA5xC9/yv/Tf/jwY4aECkK9dkktKXV9IObUx/CVo4oQQ1LdDyLtrnMdFcVnp60Jcgc1DUce2tmf58+DTrduvEGVQZVB1WuDqgqsUi2FAGsMqjvlFbj0VKLocJsyVbIltqK8UO9DzVqBTOXtmqrdfxuoWjdqfYZbhluGW68Nt7yn5rE1dCmw1FwiQhXVXSyNfCFMTS0gRwm+D4aO6PpobQiPEbqCy7fHrVs3cjIgFl4GiH38YyBmIHZ6IKZ+l2q/ee8CN9I2lDqde5WQWrq0FLBQUAWq4quo5B0qE+h8daSiDunUQOx80YC3aTj8c5eGvSNwm1xOAvrwZULfgWBv0GfQd0rQJ5TUgrPGmB60o4pJ70eOXbl3ITmlsGjrEyEVAjFraYcUAgYqrkgx6Pua0CcGfQZ9Bn3PA32RnL4xVD7arngvrkIqSmpWvebYgpKctUiYR21qBzyycqqKT71JGS8D+m5qebipBpPwR6p5OaHFvvpCEfMzJWKIaYj59IjpPA014DgVqVIotXa1BCEYnnJKHIWGV86rsE8xqUfZWibWnrEHkGyIeQKIOQwxDTENMZ8HMQO3ypl7HQDVj0DicPiQhvqahSoMlWn3VQPt5FCdzaLOpWscVY7T8NvZn9rm1c/9/e3tchuKnL1x52fvrn47O0DeAVkfeOAffqBm9dgDefgBPdYHPdYHOXjsQZhs/frTD79dvW+TKbUaihwQ07k/d+frFvXW/8Ut3H351q2Sq1389v7y+rBh8V/xXO//xefHyUNvPJyrMepQnNd4eMIJ5h24c+/V8dcBoXdEsFVTm5mvunnvkg5dllmAPkatoFakQ2u/j+cRSK2WtbPZYDwP8xefz7twaA8BIU6alIjzbXKDjSwQOJ+GJ1rCxyLl/fC2mu7+djhQAzp4Pn47TNYm6QEP/Sp5s98Y937jQRbg4fw4qW7VEt5rCd2xXxXK4W3ehRfoHpWBcOs38qHfBId+E+79HuSnLfHeUjyIHqI2/VFLUSW29xt26TBuVCra3Ht7yn/2q9TOfjEe+kXe+yU4tLTzr7EebNU43muJ+dhv2qUjsFGZ3D0qk+ri0O+0iPkLD/2y2/tlPrSEu+SENo2leE9jaibHfneqdSBuVCa8R2XSdw798mZXvNmV7HZFbmuJNsnp7VYN/T2NoV92xXF/e7Nytc57VGLY7Uo2u1J8OXTsd5uEzYIZdkrIu01nSPd0pna096xOx/72bv943/5RdsvybjMtHZ9b1343rm048BwNW2O4qY3iPbVRPBpX2GuT34cA3R8ChLtxedisS61k63q3Y6100HqAXYIQ9sfunubYHe0r7ChAsI8Cvj8KGHb78mEzMJ38tq7jbmJ04JLDfq8+wKY8xnvKYzqaWIi7jMI+EPj+QGDeTczHzcZ83IzMp6OV8dbYPrrnH8QONSXc056Eo5UF3GUU9rEg98eCpN3KfNrNDHcz2yvDBkEcaBdhhE17Ih9rbzq0x673Yana3x/dGw5adAQwp02BT0lc8gf1xmnsfr9StRwu5njYiibU3X1did+fTQM6XEyZHopAzeDu6xOM92eThsPFNNNt9kg6ftx2pVwcr+K64uOVjpzj1bEGOreu4ro61piYcLxaNWDVgFUDVo2waoRVI64acdWIq0ZaNdKqgasGrhq4atCqsTjHxTkuznFxjotzXJzT4pwW57Q4p8U5Lc5pcU6Lc1qc0+KcFue0OKfFOS3OaXFOi3NanNPinBbntDinxTktzmlxTotzWpzT4pwX57w458U5L87Z37aS6WeHDbI3Yzk43puztOnO4xJYXGKSJSZZzKQbHmhJ5zjYJC0DUW9tc7I2ShV2IAQBOBTxNIMb13Av2kbHRLidR572cOMF7kV8fE3Fc7zCj1+bFuL3q7iu+N5r+2Qzr3aBTbnce22fGOYVH18LcNsl/ff0iP9W7syH6/eX9fqi//7z5fv/WtaMbem0NQtbs7CsGcuaMagyqDKosqwZwy3DLcMty5r5xn9IvwnqLXfGcmcMyl4blHFRB4v1Pc/MsYrjkBzICKO43H2vg5R8pUBbq0mNX6NKFWtPUcnsFE8TyiyDxraRGwAaAL6uDJoXA4CWR2MAaABoeTTPDoCWTWN7ww03DTdfWTbNa8dNy6kx3DTctJyaBx/cgKNl1lhmjWXWWGaNZdZYZo1l1lhmjWXWWGaNZdY8eWbN7m3FeCOcpC6k/udvjI7ornI2lzQEB/c8zqkGP7tcGTvbosrF28tf+8VNz8+TtOOfMGvHP8mWUiQdYyLfy6oIF5e/ZB8WRlsVsVWRJz/D2EuBUDNmx82nLKUo4PbRe1Ueggoo14DjsIc0ar+xqWfetJJ6vH6Ae6rVZP9caTuGVYZVhlXfBVa10Vr1uehLUvKotZYcsTZFJQ1jVe3CM69H5aI407zi2tRTrKXmTFTSN8KqJ8rbMeAy4DLg+i6Aq/SE0mNWlns7JEl7ioULQsuVY9HwsSqolMRqRlRRm3VdNaomQzyeLm/Hn0rizpdhWXgZWPaliTuGZYZlz7D9CEtlQc6jkMqJStN/RdvHgUElg11xC5raz3Dsao6txVJ8L6wExNJOFMv+ev+RpLly7J5w4/qXISC+TAT83I3rhoCGgM9wegTn0EZOvgP53GfjyKonLl3tYLDCY2euvXEKZRQBDlE7y509DejDEPAJEFAMAQ0BDQGfBwGRBmtcWr3yUnpLVKWlpCL2yA0YQp5/NEZOdXRPnVUxBX3iWKta6CgvCgE/sQf9gWpfeQ/6lwFnfaHA+ZkSMeA04HyGMxJTIaCsvWlNhOG1byWhtJSl96LWoB1k31V7gFrITt1KxNR6U6wJzoDzdIBzGHAacBpwPtPJZymNitDVj0xSoRXMkIe4HHsV5V9lVlS6pDQHbuKrlFJUXFoUvOrKkncseceSdyx5x5J3LHnHkncseceSdyx5x5J3XsVncQ6rFVuOTeu5vb181+27OA+3zglD9PC9LF30cXfrl510bEsXJ7j5U3nqjevsZTTqqskSq0pYBVorSawdWhUMmUqornnXqk9ZTQXTcBztuzgGVQZVBlXP8Xf9VF2WGJIMcFBrBVWvb46U4tJCqijURsxFI6NAVAfM84p7q6owQPjW35dwDg23DLcMt17d0W61aGQHXWGrF/3tKLgqM5kZlL1O808KxUPRxlW0pajSelAlx9bU66rxBHDr1g2d+hdxvjcQ+9LEGgMxA7Fn2FbunbpUndDNFcEAA9v85qAynmtMqqiCCmwUcdRetI6AYIPcsLnaa5VTA7EX+S2c7x367FMQBn2nuLuHm0RXEfxQJ26wNuSVGK8MM/feI2aIeQSojTQODTqFl/lnvKRenorKoO9rQp8Y9Bn0GfQ9045wpMTMSKo/p1LOQwdaV8JUqG1EFaSkMEZQyx2itM2vA0hVKGSSJjm/DOh7md+/+e4R077jYIh5eot9Gg5r2KuBr0rCK9mlMNTeRykee5REAZXlotqYZGVR66itVWW+hAFoiHm6X74xxDTENMT82ohJrs3kCyCXFSc9txA6UG9Ue0pFg2hIrg1VoUpT225USHpXmoNSmejh5JkJYD/cOS57PxB77Ua8yeq4QZ0vSrZR6HzsAVmajaXZWJqNpdlYmo2l2ViajaXZWJqNpdlYms0zptlotPG+t4vr364ufv3pg2XYPLyr4Dv7sm8OdzdCnPDOqS9QNTyFqtXjT7fZPTlVy6c3yX2Ouu+pmv/hX5/F+b9U9f31DfFeO/OQJbCGIIfaVFp0A8T1Mo8CSTrrBt/Bi8+ORnfUAUZJuVTsz7gifKdxihrUGfQZ9Bn0vSxV8xOp+qHPd0EMLoN01Ho116T411njRh80ZC7NZ4/S56FyjZ0vSVhqnCvzzaXs68uAvu8pc9Fw0HDQcPBr4yCrH6fyhVyBoeeWAxHDcPOQOA9dnBSCKp2kcxIXveIfDhkcW6U02gvEQQNFA0UDRQNFA8XHQPHWscZy6jmX3xtCPrScZAhpCHlaCClKeM3sOjlQsATMfp7Fc9gIJuJz7hpFayztqkAqPfbBI+QWHWsFCOVVIaTBpcHlt4TL8DLg8qur+hlXG3MqQXKrYWQfMqVac+EwSvJOOjaSkEZAys1XDj7T/MjCKDhqSKy+5uuFyxeZDP+9g+wJZ4QayL5akFW3soSIGVtGwpoGiQpeWF3TESqTr941zDJzm1Qt8w/mzJGgUAUhaAay/zSTCm+zYdBs0Hxa0IwvE5q/WNXPB83Zjd58bjSkUmJReBDF3JnHFnoZhUrsNbeQIlYF6BwksddShWWEEZNB82uCZjFoNmg2aH4eaK7z5KjepVQfpBUcobRWwedKklJ3iK6jAs9w+rhzLJTb3A7fKNehdQyaDZoNml8gNItB87de0IhQIDdhaTMXDGrg7mqtEVstGLnTgECi3nKIjXONocUcfYYA3GLKBs3PAc0v8wiu7x7RT/dAGUP0V4voPYobI2Zobn7MSHJiHX8sGHMbJfYgvhJkGBn1QSqK8tGnMZwkJxHN2T5lRP+42tabTQQ2EZzaRFBf6ETwpap+vomg+Va9lOGZJIzG1bvAKehvHWqtF3AI3XUdfBxTzQ1aCaBoAamm1ijaRGATwVNNBMMmApsIbCJ4nokAc2SB6FtJHB0P51ukEABIKOSaSwgaALCUDvp8kMuBoHHzg3obXG0isInAJgKbCL5wIhg2EXzjiWAotqN0jCAtC3eJnHke7zzEhTbPdtYwIfZcfcylUqBS80ylSb6XONrDZw1/8uxg/9mHCvtPnjas4PxwjY8fPHrasP/sY4j9Z59P7P/WwcWP1LATje1EYzvR2E40thON7URjO9HYTjS2E43tRONXcaLx9C3jUYluehu3HFItkFs+6bz9yC2dPsgtz3QW7J6lXm34rFf+jn85C/D4ErjjS3DHGZwFfHwpwPGlcMdz04Loji/FeHwp3nGztCDB8aWEx5fwjk80CxbhuAinOw7MLFiE8yKc7/gas2ARLotwueMVgDuY9351JBzdnflbC/yR8ImFexncmWlnwZFwhCPhGO7MibPgSDjGI+EY78xet7W71zpoP8z4Yt6qQncjSu44xJM7DvHkj0M8+eMQT/44xJPfbGAN57T7SWs4Jw+rPqz6sOofoS75sHqMq0ZcNeKqkVaNtGqguzXCk8dVbTqwuF3SqkerHq+eeFVZ0vBLGn5JA5Y0YEkDljTgCHgJ/Kqx+IfF/4xMNnHB4n/GH7JdKf/Hq1Vj8Q+Lf7jlQ25QlwBXZ0sGgKvqEgEsEaiV7CCaYMlA4XGD0wRLBrBkEJYMwpJBWDIISwbT6b0LtDriV9UljHBjDEfboc0dOdDBS8OKZ6ga/luHtV++u7y+zG8v/q+/v7p4e3X180XN9cf+V6e2n/iBH59cavtWS3xP9PO1VnM/9WNfjnvNX45rjVJTcktW3TpPJQCgNpV0Hhhd+/WlQiqhj1wosxKdsM2p1NXomot/fzX3kYVIBVVbTLTFRFtMtMVEW0y0xURbTLTFRFtM/LqLifHjtcQH1g3vLgHiWgJ0jy8BfuLDYbtwAwW1b/WoZEmeaKlD8S2m6ODG+LSLGIO6zXTLwdt8kG0w+5vBfBPuHiLccfn+w/XFDGdLrv/5dMD72C40//kbxbwL4dRPzGyt1lJyXgX5tANo1YcGI97/0009X3M7lAXQFkA/HEALVT8ga3QsEUd3kbXvrjGkCmdoE0NnoukIjxhG7DovifKj6NYlIySiv7Uv9ntHJDREMkQyRHoeROqsPIJyIhlwwNx0mSPmVpQ6RwNRbacqcz5Rj7GoyIdSyFJKVO3RP9ygeWcf5qNrffc2Hdq2QlsJtJVAWwm0lUBbCbSVQFsJtJXAJ91W6P7GUuADWwgfWx387A2C7q82CMLaIOg+3iC4rTUewtnWf/gxf/hxuoV/nLnfY+u1uPktNJ1Chqswv/eTsWi0nXtnr8FHGFUDg+YoUlGvvDhSjYjGcal21wZJLxpPzKw2bW2oo6SthTgGi8a96rKjRj2MIftMM4zXoErHbncoSeMqbopMlTMUjTUqjSFj7ng7toZ+tqaup8zgKUmh6jUy0whIAwvG2Rs3V32trEGZBMGkUZGvoHxp902jr5rSoTXMFPKhNQRxFYvicnE5Kt5GDVU8tBh887Vr+EGxpVhKZe4JlAqn/Wp8NjTEoHZoTfvOB7lVnAcbK7spz1PbRJoinoZtQznOnKqUNiM1DQtJcgqxeKaiwYUGTMTY52n0Z+Py9+tf3vcf/nP5rs0mr9696/W6t4v3+beLQ3hy8UELNJy4yD///PayHkKLi72a0nOTZlxH1/iURp/JZU3UFrFq901LXdNI0XMNyWvMpbrDoqHW/P47aJBFLWKhsz//H73LQ+GNUAEA";
}
