using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Infrastructure.Ids;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Infrastructure.Tests;

public class IdTests
{
    // Same pattern as schema/events/event-envelope.schema.json "id".
    private static readonly Regex SchemaId = new("^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$");

    public static IEnumerable<object[]> Generators()
    {
        yield return new object[] { "Uuid7Generator" };
        yield return new object[] { "DeterministicIdGenerator" };
    }

    private static IIdGenerator Create(string kind, ManualClock clock) =>
        kind == "Uuid7Generator" ? new Uuid7Generator(clock) : new DeterministicIdGenerator(7, clock);

    // S01-AC-01
    [Theory]
    [MemberData(nameof(Generators))]
    public void Ac01_IdMatchesSchemaPatternVersionVariantAndTimestamp(string kind)
    {
        var clock = new ManualClock(1_734_500_000_123);
        var gen = Create(kind, clock);
        for (int i = 0; i < 100; i++)
        {
            clock.Advance(1);
            var id = gen.NewId();
            var text = id.ToString();
            Assert.Matches(SchemaId, text);
            var bytes = id.ToByteArray();
            Assert.Equal(7, bytes[6] >> 4);           // version
            Assert.Equal(0b10, bytes[8] >> 6);         // variant
            long ms = 0;
            for (int b = 0; b < 6; b++) ms = (ms << 8) | bytes[b];
            Assert.Equal(clock.UtcNowMs, ms);          // first 48 bits
            Assert.Equal(clock.UtcNowMs, id.UnixMs);
            Assert.True(Uuid7.TryParse(text, out var parsed));
            Assert.Equal(id, parsed);
        }
    }

    // S01-AC-02
    [Theory]
    [MemberData(nameof(Generators))]
    public void Ac02_TenThousandIdsStrictlyIncreasingWhenClockStandsStill(string kind)
    {
        var clock = new ManualClock(1_734_500_000_000);
        AssertStrictlyIncreasing(Create(kind, clock), 10_000, _ => { });
    }

    // S01-AC-02
    [Theory]
    [MemberData(nameof(Generators))]
    public void Ac02_TenThousandIdsStrictlyIncreasingWhenClockGoesBack(string kind)
    {
        var clock = new ManualClock(1_734_500_000_000);
        AssertStrictlyIncreasing(Create(kind, clock), 10_000, i =>
        {
            if (i % 1000 == 999) clock.Advance(-5_000);   // jump back 5 s
            else if (i % 3 == 0) clock.Advance(1);
        });
    }

    private static void AssertStrictlyIncreasing(IIdGenerator gen, int count, Action<int> beforeEach)
    {
        var seen = new HashSet<Uuid7>();
        Uuid7? prev = null;
        string? prevText = null;
        for (int i = 0; i < count; i++)
        {
            beforeEach(i);
            var id = gen.NewId();
            var text = id.ToString();
            Assert.True(seen.Add(id), "duplicate id " + text);
            if (prev.HasValue)
            {
                Assert.True(id > prev.Value, $"#{i}: {text} <= {prevText}");
                Assert.True(string.CompareOrdinal(text, prevText) > 0, $"#{i}: string order {text} <= {prevText}");
            }
            prev = id;
            prevText = text;
        }
    }

    [Fact]
    public void TryParseRejectsWhatTheSchemaRejects()
    {
        Assert.False(Uuid7.TryParse("01936F3C-7A10-7C3E-9A4B-1F2E3D4C5B6A", out _)); // uppercase
        Assert.False(Uuid7.TryParse("01936f3c-7a10-4c3e-9a4b-1f2e3d4c5b6a", out _)); // version 4
        Assert.False(Uuid7.TryParse("01936f3c-7a10-7c3e-ca4b-1f2e3d4c5b6a", out _)); // variant 110
        Assert.False(Uuid7.TryParse("01936f3c7a107c3e9a4b1f2e3d4c5b6a", out _));     // no dashes
        Assert.True(Uuid7.TryParse("01936f3c-7a10-7c3e-9a4b-1f2e3d4c5b6a", out _));
        Assert.False(default(Uuid7).IsValid);
    }
}
