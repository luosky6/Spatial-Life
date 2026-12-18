namespace SpatialLife.Abstractions.Ids
{
    /// <summary>
    /// Source of new IDs. Values from one instance are strictly increasing in generation order,
    /// even when the clock stands still or goes backwards. Implementations are thread-safe.
    /// </summary>
    public interface IIdGenerator
    {
        Uuid7 NewId();
    }
}
