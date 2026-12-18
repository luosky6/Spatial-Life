namespace SpatialLife.Abstractions.Time
{
    /// <summary>
    /// Wall-clock time source. All core code reads time through this interface
    /// (docs/conventions/coding.md §2), never through <c>DateTime.Now</c>.
    /// </summary>
    public interface IClock
    {
        /// <summary>Current time as Unix milliseconds (UTC). May go backwards (clock adjustments).</summary>
        long UtcNowMs { get; }
    }
}
