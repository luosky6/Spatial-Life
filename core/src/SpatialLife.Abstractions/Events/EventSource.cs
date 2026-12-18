namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Where an event's information comes from (envelope field <c>source</c>). Observation, inference
    /// and simulation are always kept apart (AGENTS.md rule 7). Wire names are the snake_case schema values.
    /// </summary>
    public enum EventSource
    {
        /// <summary><c>observed</c>: sensed from the real world.</summary>
        Observed,

        /// <summary><c>realtime</c>: live input processed as it happens.</summary>
        Realtime,

        /// <summary><c>simulated</c>: produced by the character's simulated life.</summary>
        Simulated,

        /// <summary><c>inferred</c>: derived by a model or heuristic.</summary>
        Inferred,

        /// <summary><c>user</c>: an explicit user action.</summary>
        User,
    }
}
