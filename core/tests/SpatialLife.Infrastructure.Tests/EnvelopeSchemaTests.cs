using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Time;
using SpatialLife.Infrastructure.Events;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Infrastructure.Tests;

/// <summary>
/// The C# side of the envelope / schema consistency check. The Python side
/// (scripts/check_envelopes.py, run by make verify) validates the same fixtures and the files written here.
/// </summary>
public class EnvelopeSchemaTests
{
    private readonly IEventSerializer _serializer = new JsonEventSerializer();

    public static IEnumerable<object[]> Valid() => Fixtures("valid");
    public static IEnumerable<object[]> Invalid() => Fixtures("invalid");

    private static IEnumerable<object[]> Fixtures(string kind) =>
        Directory.GetFiles(Path.Combine(Repo.EnvelopeFixtures, kind), "*.json").OrderBy(f => f)
            .Select(f => new object[] { Path.GetFileName(f) });

    private static string Read(string kind, string name) => File.ReadAllText(Path.Combine(Repo.EnvelopeFixtures, kind, name));

    [Fact]
    public void FixturesExist()
    {
        Assert.NotEmpty(Valid());
        Assert.NotEmpty(Invalid());
    }

    // S01-AC-06
    [Theory]
    [MemberData(nameof(Valid))]
    public void Ac06_ValidFixtureIsAcceptedAndRoundTrips(string name)
    {
        var json = Read("valid", name);
        var envelope = _serializer.Deserialize(json);
        Assert.Empty(EnvelopeValidator.Validate(envelope));
        var again = _serializer.Serialize(envelope);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(again)), $"round trip differs:\n{json}\n{again}");
        Assert.Equal(envelope, _serializer.Deserialize(again));
    }

    // S01-AC-06
    [Theory]
    [MemberData(nameof(Invalid))]
    public void Ac06_InvalidFixtureIsRejected(string name)
    {
        var json = Read("invalid", name);
        EventEnvelope envelope;
        try
        {
            envelope = _serializer.Deserialize(json);
        }
        catch (EnvelopeFormatException)
        {
            return; // rejected structurally
        }
        Assert.NotEmpty(EnvelopeValidator.Validate(envelope));
    }

    // S01-AC-07: every source and domain value, optional fields present and absent.
    [Fact]
    public void Ac07_CsharpBuiltEnvelopesAreWrittenForSchemaValidation()
    {
        var clock = new ManualClock(1_734_500_000_000);
        var ids = new DeterministicIdGenerator(3, clock);
        var dir = Repo.GeneratedEnvelopes;
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        Directory.CreateDirectory(dir);
        int count = 0;
        foreach (EventSource source in Enum.GetValues(typeof(EventSource)))
        foreach (StateDomain domain in Enum.GetValues(typeof(StateDomain)))
        foreach (bool optional in new[] { false, true })
        {
            bool needsLease = domain == StateDomain.Life;
            var e = new EventEnvelope(ids.NewId(), "test.sample_" + domain.ToString().ToLowerInvariant(), 1,
                new HlcTimestamp(clock.UtcNowMs, count), Envelopes.Node, source, domain,
                optional ? "{\"text\":\"引号\\\"\",\"list\":[1,2.5,null,true],\"at\":\"2026-12-18T10:00:00Z\"}" : "{}",
                leaseEpoch: optional || needsLease ? 7 : null,
                branchId: optional ? "branch-a" : null,
                correlationId: optional ? "corr-1" : null);
            Assert.Empty(EnvelopeValidator.Validate(e));
            var json = _serializer.Serialize(e);
            Assert.Equal(e, _serializer.Deserialize(json));
            File.WriteAllText(Path.Combine(dir, $"{count:D2}_{source}_{domain}_{(optional ? "full" : "min")}.json"), json);
            count++;
        }
        Assert.Equal(5 * 6 * 2, count);
    }

    // S01-AC-07: life without lease_epoch is rejected on the C# side.
    [Fact]
    public void Ac07_LifeWithoutLeaseEpochIsRejected()
    {
        var ids = new DeterministicIdGenerator(4);
        var e = new EventEnvelope(ids.NewId(), "life.need_changed", 1, new HlcTimestamp(1, 0), Envelopes.Node,
            EventSource.Simulated, StateDomain.Life, "{}");
        Assert.Contains(EnvelopeValidator.Validate(e), m => m.StartsWith("lease_epoch"));
    }

    [Fact]
    public void SerializerRejectsNonObjectPayload()
    {
        var ids = new DeterministicIdGenerator(5);
        var e = new EventEnvelope(ids.NewId(), "system.x", 1, new HlcTimestamp(1, 0), Envelopes.Node,
            EventSource.Observed, StateDomain.System, "[1]");
        Assert.Throws<EnvelopeFormatException>(() => _serializer.Serialize(e));
    }

    [Theory]
    [InlineData("{}", true)]
    [InlineData(" {\"a\":[1,-2.5e3,true,false,null,\"\\u00e9\"]} ", true)]
    [InlineData("[]", false)]
    [InlineData("{'a':1}", false)]
    [InlineData("{\"a\":1,}", false)]
    [InlineData("{\"a\":NaN}", false)]
    [InlineData("{} {}", false)]
    [InlineData("{\"a\":01}", false)]
    [InlineData("{/*c*/}", false)]
    public void StrictJsonObjectCheck(string text, bool expected) => Assert.Equal(expected, EnvelopeValidator.IsJsonObject(text));
}
