using System;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Storage;

namespace SpatialLife.Abstractions.Runtime
{
    /// <summary>
    /// In-process event bus over the event log (S02-Q10). Publishing only enqueues; the runtime's single
    /// pump thread later appends pending events to <see cref="IEventLog"/> in one batch and then dispatches
    /// them in publish order (S02-Q9). All state changes happen inside the pump, never inside
    /// <see cref="Publish"/>.
    /// <para>
    /// The publisher fills in source, state domain and HLC; the bus does not change the envelope. An event
    /// whose ID is already in the log (a <see cref="AppendOutcome.Duplicate"/>) is not dispatched again.
    /// </para>
    /// </summary>
    public interface IEventBus
    {
        /// <summary>
        /// Queue <paramref name="envelope"/> for the next pump, where it is written to the log and then
        /// dispatched. Safe to call from any thread. Throws <see cref="ArgumentNullException"/> for null,
        /// <see cref="EnvelopeValidationException"/> when the envelope is invalid (nothing is queued), and
        /// <see cref="InvalidOperationException"/> once the runtime has stopped accepting events (shutdown begins: the pump still
        /// drains what was already queued, but nothing new is accepted).
        /// </summary>
        void Publish(EventEnvelope envelope);

        /// <summary>
        /// Receive every stored event whose <see cref="EventEnvelope.Type"/> starts with
        /// <paramref name="typePrefix"/> (ordinal comparison; empty matches all). The handler runs on the
        /// pump thread, after the event has been written, in publish order. A handler that throws is logged;
        /// other subscribers still receive the event and the event stays in the log (spec §7).
        /// Call from the pump thread or during module construction / <see cref="IModule.Start"/>. A subscription added while events are being dispatched takes effect from the next pump. Dispose the
        /// returned handle to unsubscribe; events already being dispatched may still arrive once.
        /// </summary>
        IDisposable Subscribe(string typePrefix, Action<StoredEvent> handler);
    }
}
