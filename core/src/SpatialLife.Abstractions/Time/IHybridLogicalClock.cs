namespace SpatialLife.Abstractions.Time
{
    /// <summary>Outcome of <see cref="IHybridLogicalClock.Observe"/>.</summary>
    public enum HlcObserveResult
    {
        /// <summary>The remote timestamp was merged; later <see cref="IHybridLogicalClock.Now"/> values exceed it.</summary>
        Accepted,

        /// <summary>
        /// The remote timestamp is ahead of the local physical clock by more than the configured
        /// maximum drift (<c>runtime.clock.hlc_max_drift_ms</c>). The local clock is unchanged; the caller
        /// decides whether to drop or quarantine the event.
        /// </summary>
        RejectedDrift,
    }

    /// <summary>
    /// Hybrid logical clock (Kulkarni et al., 2014). Values returned by <see cref="Now"/> are strictly
    /// increasing for the lifetime of the instance, even if the physical clock goes backwards.
    /// Implementations are thread-safe.
    /// </summary>
    public interface IHybridLogicalClock
    {
        /// <summary>Timestamp for a local event or an outgoing message.</summary>
        HlcTimestamp Now();

        /// <summary>Merge a timestamp received from another node.</summary>
        HlcObserveResult Observe(HlcTimestamp remote);

        /// <summary>The most recent value issued by <see cref="Now"/> or merged by <see cref="Observe"/>.</summary>
        HlcTimestamp Last { get; }

        /// <summary>
        /// Raise the clock to at least <paramref name="floor"/> (no-op if already later). Called after opening
        /// a store with its largest HLC, so timestamps never go back across restarts.
        /// </summary>
        void Seed(HlcTimestamp floor);
    }
}
