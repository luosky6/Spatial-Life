using SpatialLife.Abstractions.Time;
using SpatialLife.Infrastructure.Time;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Infrastructure.Tests;

public class HlcTests
{
    private const long MaxDrift = 60_000;

    // S01-AC-03
    [Fact]
    public void Ac03_NowStrictlyIncreasingAndNotBehindPhysicalClock()
    {
        var clock = new ManualClock(1_734_500_000_000);
        var hlc = new HybridLogicalClock(clock, MaxDrift);
        HlcTimestamp? prev = null;
        for (int i = 0; i < 10_000; i++)
        {
            if (i % 500 == 499) clock.Advance(-10_000);     // roll back 10 s
            else if (i % 7 == 0) clock.Advance(1);           // otherwise mostly stand still
            var t = hlc.Now();
            if (prev.HasValue) Assert.True(t > prev.Value, $"#{i}: {t} <= {prev}");
            Assert.True(t.WallMs >= clock.UtcNowMs);
            Assert.Equal(t, hlc.Last);
            prev = t;
        }
    }

    // S01-AC-03: counter overflow moves wall_ms forward instead of wrapping.
    [Fact]
    public void Ac03_CounterOverflowAdvancesWall()
    {
        var clock = new ManualClock(1000);
        var hlc = new HybridLogicalClock(clock, MaxDrift);
        hlc.Seed(new HlcTimestamp(1000, int.MaxValue));
        var t = hlc.Now();
        Assert.True(t > new HlcTimestamp(1000, int.MaxValue));
        Assert.Equal(1001, t.WallMs);
    }

    // S01-AC-04
    [Theory]
    [InlineData(-5_000)]   // remote behind
    [InlineData(0)]        // remote equal
    [InlineData(30_000)]   // ahead, within drift
    [InlineData(60_000)]   // ahead, exactly at the limit
    public void Ac04_ObserveAcceptedThenNowExceedsBoth(long remoteAheadMs)
    {
        var clock = new ManualClock(1_734_500_000_000);
        var hlc = new HybridLogicalClock(clock, MaxDrift);
        hlc.Now();
        var localOld = hlc.Now();
        var remote = new HlcTimestamp(localOld.WallMs + remoteAheadMs, remoteAheadMs == 0 ? localOld.Counter + 5 : 3);
        Assert.Equal(HlcObserveResult.Accepted, hlc.Observe(remote));
        var next = hlc.Now();
        Assert.True(next > localOld);
        Assert.True(next > remote);
    }

    // S01-AC-04
    [Fact]
    public void Ac04_ObserveBeyondDriftIsRejectedAndClockUnchanged()
    {
        var clock = new ManualClock(1_734_500_000_000);
        var hlc = new HybridLogicalClock(clock, MaxDrift);
        var before = hlc.Now();
        var remote = new HlcTimestamp(clock.UtcNowMs + MaxDrift + 1, 0);
        Assert.Equal(HlcObserveResult.RejectedDrift, hlc.Observe(remote));
        Assert.Equal(before, hlc.Last);
        var next = hlc.Now();
        Assert.True(next < remote);
        Assert.Equal(new HlcTimestamp(before.WallMs, before.Counter + 1), next);
    }

    [Fact]
    public void SeedNeverMovesClockBack()
    {
        var clock = new ManualClock(5_000);
        var hlc = new HybridLogicalClock(clock, MaxDrift);
        var t = hlc.Now();
        hlc.Seed(new HlcTimestamp(10, 0));
        Assert.Equal(t, hlc.Last);
        hlc.Seed(new HlcTimestamp(9_000, 4));
        Assert.Equal(new HlcTimestamp(9_000, 4), hlc.Last);
        Assert.Equal(new HlcTimestamp(9_000, 5), hlc.Now());
    }
}
