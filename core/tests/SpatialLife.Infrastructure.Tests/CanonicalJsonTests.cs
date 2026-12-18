using SpatialLife.Abstractions.Events;
using SpatialLife.Infrastructure.Events;
using Xunit;

namespace SpatialLife.Infrastructure.Tests;

/// <summary>Review fix 1: canonical payload form (compact, number tokens verbatim, uniform string escapes, idempotent).</summary>
public class CanonicalJsonTests
{
    [Theory]
    [InlineData("{}", "{}")]
    [InlineData(" { \"a\" : [ 1 , 2 ] } ", "{\"a\":[1,2]}")]
    [InlineData("{\"n\":1.10}", "{\"n\":1.10}")]
    [InlineData("{\"n\":1e2}", "{\"n\":1e2}")]
    [InlineData("{\"n\":-0.000000000000000000000000000000001234567890123456789}", "{\"n\":-0.000000000000000000000000000000001234567890123456789}")]
    [InlineData("{\"n\":123456789012345678901234567890}", "{\"n\":123456789012345678901234567890}")]
    [InlineData("{\"s\":\"\\u00e9\\/\\u0041\"}", "{\"s\":\"é/A\"}")]
    [InlineData("{\"s\":\"\\b\\f\\n\\r\\t\\u001f\\\"\\\\\"}", "{\"s\":\"\\b\\f\\n\\r\\t\\u001f\\\"\\\\\"}")]
    [InlineData("{\"s\":\"\\ud83d\\ude00\"}", "{\"s\":\"😀\"}")]
    [InlineData("{\"s\":\"\\ud800x\"}", "{\"s\":\"\\ud800x\"}")]
    [InlineData("{\"s\":\"2026-12-18T10:00:00Z\"}", "{\"s\":\"2026-12-18T10:00:00Z\"}")]
    public void CanonicalFormIsCompactVerbatimAndIdempotent(string input, string expected)
    {
        var once = CanonicalJson.Canonicalize(input);
        Assert.Equal(expected, once);
        Assert.Equal(once, CanonicalJson.Canonicalize(once));
    }

    [Theory]
    [InlineData("{'a':1}")]
    [InlineData("{\"a\":1,}")]
    [InlineData("{\"a\":01}")]
    [InlineData("{} x")]
    public void InvalidJsonIsRejected(string input) =>
        Assert.Throws<System.FormatException>(() => CanonicalJson.Canonicalize(input));

    [Fact]
    public void DeserializeKeepsNumberTokensAndEmitsCanonicalPayload()
    {
        var json = "{\"id\":\"01936f3c-7a10-7c3e-9a4b-1f2e3d4c5b6a\",\"type\":\"system.x\",\"schema_version\":1," +
                   "\"hlc\":{\"wall_ms\":1,\"counter\":0},\"node\":\"n\",\"source\":\"observed\",\"domain\":\"system\"," +
                   "\"payload\": { \"a\" : 1.10, \"b\": 1e2, \"c\": 0.1000000000000000055511151231257827, \"d\": \"\\u00e9\" } }";
        var e = new JsonEventSerializer().Deserialize(json);
        Assert.Equal("{\"a\":1.10,\"b\":1e2,\"c\":0.1000000000000000055511151231257827,\"d\":\"é\"}", e.PayloadJson);
    }
}
