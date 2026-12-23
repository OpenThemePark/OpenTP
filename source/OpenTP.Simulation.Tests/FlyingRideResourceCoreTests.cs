using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTP.Simulation.FlyingRides;
using Xunit;

namespace OpenTP.Simulation.Tests;

public sealed class FlyingRideResourceCoreTests
{
    private const uint Base = 0x2000000;
    private const string Payload =
        // RESOURCE_ORACLE_BASE64
        "H4sIAAAAAAACA+2d/XIaO9LG74W/oUqf3a3cyqnUltRq5XjXsVO2k619t869v60BbDDg2OccCLBKbDOjGYSk0e9RP2g+/jt7/D27CLNPM+AmNnlsUnOimjAEYKm2aqqpZLMl9tEyWBYDhVI2UpIjLlgDFJzNZ5wf5XH26bf/zu7yV9E8b2+a8H/4VhZmYXSHdnN7O/vk0nz274ebp2nf38zcfp7/Fqa/NPc+xgBEumLdlGahJ2JI1umalnW5D1noq2CWqykEXfXJzaPxyftpNWoWCX10U34xhGnf6IzRVUzLnEg39wJYM20GQGemT3e6g1luoSkbouWq5rNciG69sN6TpjzQLEtnwWuCBXJaIHSrFJpbzcIZiyH2KphAUyUw6p6rBJojTovRmDktU9EvP0WXtATrRFh+Ykx+ag9DCJp/X7RRa2TRUlyu6ZsCgPn8eT77Pd/VWz1AZj57kMf77w+sK8vGCJqWb2/vOT/d3N/940Gevj/cTXtupL4cvVUjaJ5y9yQPL1s05VbyD9lK2cji6/enaWG15f6bPDyv/zbjB8lPMtNWmGv/sE6rh1EXF17bwwbT/wIiOtubaZbrP78/Ps36vtpcvZFmX+9/SE9YOBswkIdA67ek+XPa9O4H0ZI+9r17PbRBvt8+9WKYef9/9/329nPv27e3PXFdB/m07qqfzCevoCQtmjSuuRij+eva8l8C1mU2MQfo62RCWW+bacY3X/MX+cczhrFBNdEpeEl7fCKxlJiYQHJGjtVTZsrOKKSByWpvbgFqtN447SDiZn/M9+IXfCJ7lQgubLAOHAW6bBg36vFuLLfecxjQzSY6E1Q3S/4K2s1NH8H3VS1fQN7K8MDyUTFfNfmnVd8Ps1WLbyb89T12xcQy+VCaFrZyEW+NYhicp1TIkfEWGkjSSgQrVKmA8xJC9Mofo+oQHhITiNHH6xSTXjW4bB2ZqvB+CVnt/oZ6LNvkXIRjWd7XmrFM/ZBcPFdrQylW2Wy9XKU0cEwR0HqnHEosiOLEsgYbJEawNG+Ci9ww1VZr1BpwMFwquOZDJgn7pQEvOMwH2JIFNCtZQM0elwurPTFcliLgazFI1uwXAzykA8tGOBMJwNf044fAx23mcd7/XyXkSrJj5oTok0yuAq01KL4ZEFCPT057PLbYAUfva5GMzjM0XyFzOwT5ZZuJt0B/DgnRXzTyG/V4N/xb7zksA5tNdG5mQkt+yEzopj9lJpa13GMmeoYHlq9STIQYgiOpwbFkCNlU/aMFi8jgOBmKKi3kC9gQwXiu2oebZyRCMaUeEpPLNhNviolWzaXL1pGpCu+XkNXub6jHsk3OyExoefeYCU39qJlYVmvbTPRstl6uUhqql+Aqkg9Gy6vFN9wSsoHI3PpUQvY5JuZoS6CUIyc21TiQ5jNiPvClZUqX6yasM25TGHQdwnoL6iek1eJ691VOFyMM6bUoAGiH3CsK6ZAgPDfFmahB2lGC9DEVSK8UQN++/LnOgKBBSFUpdoExNU6+9zQnEWppFYNqArATYyVYQg4KmQuWbSbUY5DCQeov2l78jPx1nOjJXrgEbNTk3Vqw9Z43RGGzlc7MZPSiHzAZfdOfMRmrWu6ajCnDA8vX+bUkElQpLrWUsk3VWq84+po9NXJZnJqQmkRjhqiduzpnwTr1HzaztFT5oKZctMv4qaZADB4vXU6mSrxfSVa7vyUiy2Y5H6/RC7zrNXrqB73GqlpbXmPKZuvlKhXC5R5TiK1cE7cAIeoqk1pSYFMCc7INczK+ZQ0/wFvJTM1VCa1ZrmW/QqihvWSz0Xvepjx4/7xF87RmvUzrVISL0obp+4ZXwqCh5l5heP3dxKYqrFvjTCShF/WVHvSkj4jBqjYvSrDMc/l7pSGCoSg1B4TYFCUSb5OhllEjgBBiLKZ5h9VGhlaDUiISYjAcmgkZzGEBuHDf8bYIvISOly4GGzV5tyhsvecNcdhspbPzHeaw7zB/0neYQ77DzA8tX6eoFKexgpZXJGvZKMakNUmu2uZiiF5iLiFlk7O1qVAqUk0DpaGXuog/LCoXbjx+Iio90IRL15OpEu+XktXub6nIslnOyXjAXuMBHzcesMd4wHz75TqNhzjsvcl0oeCUVQ5b85hVExPmWH0U4FazRwaDtbaUG0ZqpiZrxdkDEnHJsxzOOLcpD7oen7cok3aa5ujLtE5NF2Y8duY5MEA8YDwOTnS8tMa5GI/dqQ77wbkO+3qyY8pz9XuVAlCoIsecmaD3+xpqzLXm2kMGGzOSgA9tqhVZzoAEtnLTgIEgJ+HDAnDRxuNnIrCOHd004XHJYrBRk3eLwtZ73hCHzVY6M+PhDk94uD854eEOTXi4jUmO18tXKSrRBdeqISmVtcG0P0YKpbQqkFgVRW0H1ORIgwqI6kIwk6m1Fu1vQAHcYVG5aOPxU1GB6D1eup5MlXi/lKx2f0tFls1yPsbD753x8B+f8fB7Zjz8cqpj4+UqJaIBMxUvUSiaaBtkCSYHJLKqExwYQkytsOoBSqMcybV+ylUNtoRs46ZEfNHGeFyYxTh7++yEYd4vOF41/jiT+wRncu+9vnuP7+eSwLMJVpkSwxWL01E7NMcYkWwnJBfKqbYWCqiGJCFfYwLLTVrZxc9e6VVSF4/fsvHHhRTnhF/xjEKEqRQyhfqo5qNHa7Qr98k/ZNGxPDtRd55Sy/3OCQUKVmM9+rJ39Bv4nfHoN/A7J/wShiYSmZgdpNBybj5nZ5rNwcXKxWbPOiaGwq6xxqHOS4olBUpcQGgXPx3+Rvh5ngAulq2/GAHouJTwqPcliZyNVNdAWlZejURCLC01RbBk4lD1tyWjvRSN/mSjxw8yQZHcytZse++Rtz9ksXFEhriMK5P/bjlZdbNJTza6Wgd9Q2kWSVtmWxzmbr478r455FqwAGJNbCHXkkPOHlqm3r1SJBaGyv27YQehghHQpguWKDVG53zeT8cYcQcUx4XC7mfBngsCw/QNAo5KgNkLgNnX/6e22D52b4V4i/Qc4zm7jN02Yzwyvi2XwupvMG/cYvIYcNlB16DrqHTZ/XjZvXz1+v8lvLy+9ZzwGuHbwOu4eO0P3+zZhG8vX64MFAYKx0Rh+2u8HSReNv9qNOrNYy63UgcQ5/dlunVjIutUE1nv/e7813zZja2hcoMNjEdwWKuzICwiKffbbocUbekdmiPbXPrpW5WsuMrcLznZOm1cvn57+s/A/Qxxh4H7wH0a4IORhlqqoC+ZDdZCbF1OCng/UawJe5F+KksuxSuNFiF24pvimkA2cf968/h4c/dl8S8Z0J8h9KtPoAH+AP/TrDlIlbwUWyhWHbtjxxwci+n3yq3VIHubKIqG/hQcpn7eWsEsmiDbN9teg/8tP2hBBvvnyH7PdnkN5GD/f539AC4GHe5LC2wt+8StcpRYnKSUjaeUC1fXTNF4wPhYOAeLyFC4qA6kTfbv5IsenB+y4Pvvg/3zZL/vNc6SG+xP14dAEh3QG+VcyNnadE1KMtjQ11qiBgQMOsprP9BBPwNEFQvWtqgEpm0H/P8nD/cL7Tt34zu9c+R+2jR8/sC+D/n9qRYhV1e0i2sFS9auRMY27bXRa0BvUmxCNnqf+xN2rMRafVHKtDMxbz0Oo37/dnvT56SH0z/XEb/ngDjQH+ir0/dYvXiwQSP56MBnbzS4LxnRew3/c/VshfpFauBQctUfU6u+CRJZuxXtP+Uv44K0Mad9DNL3oWvm5uA1KB8BaxcKn0UbkbNHz1kaWuurQWytULPkY46p5lZNqTmpMzYmpgKMtUIWMMnuQkGDikHFiaigY2FhDDXtH431tWhD2wy5KRGYgx5H7ZQOxFLgEDVSbN5q5FhMMTWhgVyK28Wi5zu4GFychAvtJBczXoxrnAYXp+JiYY+ERZJECoPY5AnEMfucOCSR/s1izhFdCFG3G2GTsRVUVLwQJEsEuvwaCxzeYlBxGirwaN7CtprUb0O/JMM3jMVrFGVNk1Kqs+grJ5spGNFQirIJkVkQMQlJ0sGFd6EY3mJQcSoqjuYtiJldYe3vDRgSGdajWQR8ts1KrpwNJhKjn1Z8KL5Wn02qKGpKoOKesWJ4i8HFybg4nrf4+8eL4S0GF6fi4mjegogdhlZEj2G/pWyVJpric3EEzaakNsOn4nUEYcLsSy22ZO0DGXyCEl5jYcfExcDiRFjY481c6AjgHGDJ0EDIODGZrA85RWCjLS4ASVfJolShYlJyppZktZfZ3jf2YDHsxeDiZFwczV+g145AMUixlGz1NnaL4bN2myZVq4sVteNkzxVSqU0gOiaqrpEXU/aBMQzGION0ZBzPYRxhzBgWY5BxMjKO5jEiRCNRrTbFYgyyFcdoCqIBj16PKFSXva/iopKRTT8tMrIe4QTUbwT6GgzNdZiMAcZpwFg+Y+gy5rs7GMNmDDJOR8bFnCPV0RhGY7BxQjYu5zypDsewGoON07FxMedKORheY5BxKjIALmZGo4MxvMYg43RkXMycRkdjeI3BxgnZuJxZjQ7H8BqDjdOxcTHzGgsXhtkYaJwIjd7bLsZtTGgMuzHYOCEbF+M3JjiG4Rh0nJKOy3EcEx7Dcgw6TkjHRXiOfmfJQcWg4lhUmNd3hVs/l2/zjm9m51lJr+/odtwHJj0+ZW3qQcGg4EgUeBM13kfA1zRsbNih4nnbT+n4VY80+RsRfHmywZdB4iDxyCQmMPtJnDYcIDGB+V8g8e5+8SBfbh6fHsYth8/wlsN98bovWnznvYB/GiHGIClEVPODTY9lTt6wt8SVDFrje6/RI0sYKqWai6+BsFFWo1Qp27R1+vBU9cXN3Y98e1Oz1nbxRe5W9RmUjOFql47lPnq4rv623K/uI7wzJO4+WN08P1ddGit6/fnqwa+fnZ6AdZlNzAGWz1kP5fm56vNfNMIyY4VsOQIKsqlBS2lD1SMQNNHazMBZwCJoN7SuOtaaeqeCYmMzbet06+nDdJB9yjd3j4tHbWB+krr4dn/TizXkZMjJewbb6ciYdWu+gPz5iuVlW2quUmiaCkxUGrLnbPs3vRrGZ8N2ujNbIuOybwGx6Kvh1KxAS4DGky2N2/bMx7pBFqsngj8ubnOPYx7l4ccNay8aUjOk5i/F9cvn2j8/5ngEL29qyt6ruGpWS1KJSxHOlWJGUyFFjo6NsGRbXdAIQvrTwZiNiZQrBOdFMm3demvZfItvD/dPy4DiQZpW9PdB+fm5+KnAU+HGo4N+ZRDx1kOEriKcoFaLK9yEMFlKrVKoORMEETAMOTVPBYpy7i3WytJKIavhRZXYGpRNgVk1s+rKNz3gQ1ZG8PB3K8lekOeH03fVws/DPG6z37me4J7/yTMwjkNm9hX0aGRdDVxMo5SwtZSqRvsFoqIArbpqjWj/oRaLRReqbYIcxRaZ/fH5j/8HBVKBbajnAAA=";

    public static IEnumerable<object[]> NativeCases()
    {
        using var stream = new GZipStream(new MemoryStream(Convert.FromBase64String(Payload)), CompressionMode.Decompress);
        using var document = JsonDocument.Parse(stream);
        Assert.Equal("6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7", document.RootElement.GetProperty("sha256").GetString());
        foreach (var c in document.RootElement.GetProperty("cases").EnumerateArray())
            yield return new object[] { c.GetProperty("name").GetString()!, c.Clone() };
    }

    private static void Apply(FlyingRideResourceImage image, JsonElement writes)
    {
        foreach (var pair in writes.EnumerateArray())
            image.Write(Base + pair[0].GetUInt32(), unchecked((int)pair[1].GetInt64()));
    }

    private static FlyingRideResourceImage Image(JsonElement c)
    {
        var bytes = new byte[0x10000];
        int fill = c.GetProperty("fill").GetInt32();
        for (int i = 0; i < bytes.Length; ++i) bytes[i] = unchecked((byte)(i * 37 + fill));
        var image = new FlyingRideResourceImage(Base, bytes);
        Apply(image, c.GetProperty("writes"));
        return image;
    }

    private sealed class Boundary(JsonElement c) : FlyingRideResourceBoundary
    {
        public List<string> Calls { get; } = new();
        public override int DispatchPositionedSound(FlyingRideResourceImage image, uint device, int parameter, ReadOnlyMemory<byte> request)
        {
            Calls.Add($"allocate:{device}:{parameter}:{Convert.ToHexString(request.Span).ToLowerInvariant()}");
            Apply(image, c.GetProperty("allocation_writes"));
            Apply(image, c.GetProperty("allocation_mutations"));
            return c.GetProperty("allocation_return").GetInt32();
        }
        public override void EnterCriticalSection(FlyingRideResourceImage image, uint address)
        {
            Calls.Add($"enter:{address}");
            Apply(image, c.GetProperty("enter_writes"));
        }
        public override void LeaveCriticalSection(FlyingRideResourceImage image, uint address)
        {
            Calls.Add($"leave:{address}");
            Apply(image, c.GetProperty("leave_writes"));
        }
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void OriginalInstructionsMatchConnectedLifecycleImagesAndOrderedCalls(string name, JsonElement c)
    {
        var image = Image(c);
        var boundary = new Boundary(c);
        var actual = new List<int?>();
        foreach (var op in c.GetProperty("operations").EnumerateArray())
        {
            int V(int n) => unchecked((int)op[n].GetInt64());
            actual.Add(op[0].GetString() switch
            {
                "resolve" => FlyingRideResourceCore.Resolve(image, V(1), V(2)),
                "create" => FlyingRideResourceCore.Create(image, V(1), V(2), V(3), V(4), V(5), V(6), V(7), boundary),
                "adjust" => FlyingRideResourceCore.Adjust(image, V(1), V(2), V(3), boundary),
                "move" => FlyingRideResourceCore.Move(image, V(1), V(2), V(3), V(4), boundary),
                "release" => Release(),
                _ => throw new InvalidOperationException(name)
            });
            int? Release() { FlyingRideResourceCore.Release(image, V(1), boundary); return null; }
        }
        Assert.Equal(c.GetProperty("results").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? (int?)null : x.GetInt32()), actual);
        Assert.Equal(c.GetProperty("calls").EnumerateArray().Select(x => x.GetString()), boundary.Calls);
        Assert.Equal(c.GetProperty("image_sha256").GetString(), Convert.ToHexString(SHA256.HashData(image.Bytes)).ToLowerInvariant());
    }
}
