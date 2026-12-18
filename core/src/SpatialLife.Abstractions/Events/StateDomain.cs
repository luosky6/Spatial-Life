namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// State domain an event belongs to (envelope field <c>domain</c>, spec §11.1). Wire names are the
    /// snake_case schema values. Events in <see cref="Life"/> must carry a lease epoch.
    /// </summary>
    public enum StateDomain
    {
        /// <summary><c>real_world</c></summary>
        RealWorld,

        /// <summary><c>memory</c></summary>
        Memory,

        /// <summary><c>virtual_assets</c></summary>
        VirtualAssets,

        /// <summary><c>life</c></summary>
        Life,

        /// <summary><c>tasks</c></summary>
        Tasks,

        /// <summary><c>system</c></summary>
        System,
    }
}
