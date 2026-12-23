using System;
using System.Collections.Generic;
using System.Threading;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Runtime;
using SpatialLife.Abstractions.Storage;

namespace SpatialLife.Infrastructure.Runtime
{
    /// <summary>An event the log refused for good (ID conflict or invalid envelope); kept for inspection, never silently dropped.</summary>
    public sealed class RejectedEvent
    {
        public RejectedEvent(EventEnvelope envelope, Exception error)
        {
            Envelope = envelope;
            Error = error;
        }

        public EventEnvelope Envelope { get; }

        public Exception Error { get; }
    }

    /// <summary>
    /// The write-then-dispatch bus (S02-Q10). <see cref="Publish"/> only queues. <see cref="Pump"/>, called from the
    /// single pump thread, takes up to <c>max_events_per_pump</c> queued events, appends them to the event log in one
    /// batch, and only then hands each newly stored event (duplicates are skipped) to the matching subscribers in publish
    /// order. Events published during a pump wait for the next one.
    /// <para>
    /// Append failures never lose events silently: an I/O or other transient failure leaves the batch queued (in order),
    /// logs the error and rethrows from <see cref="Pump"/>, so the next pump retries it. A deterministic refusal (ID conflict
    /// or invalid envelope) rejects the whole batch in the store, so the bus retries the events one by one: the good ones are
    /// stored and dispatched, the refused ones are logged at Error, counted in <see cref="RejectedCount"/> and the latest kept in <see cref="LastRejected"/>.
    /// A repeating failure is logged once, and again when it recovers.
    /// </para>
    /// Pump is not re-entrant and must be called from one thread at a time (otherwise it throws). Subscriptions added while events are being
    /// dispatched take effect from the next pump. Assumes the bus is the only writer of the log while the runtime runs (the per-event sequence numbers handed to
    /// subscribers are derived from <see cref="AppendResult.LastSeq"/>).
    /// </summary>
    public sealed class EventBus : IEventBus
    {
        private const string Category = "event-bus";

        private readonly IEventLog _log;
        private readonly ILog _logger;
        private readonly int _maxEventsPerPump;
        private readonly object _gate = new object();
        private readonly List<EventEnvelope> _queue = new List<EventEnvelope>();
        private long _rejectedCount;
        private RejectedEvent? _lastRejected;
        private string? _failureKey;
        private int _pumping;
        private bool _accepting = true;
        private Subscription[] _subscriptions = new Subscription[0];
        private bool _stopped;

        public EventBus(IEventLog log, ILog logger, int maxEventsPerPump)
        {
            if (maxEventsPerPump < 1) throw new ArgumentOutOfRangeException(nameof(maxEventsPerPump), maxEventsPerPump, "must be >= 1");
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _maxEventsPerPump = maxEventsPerPump;
        }

        public bool HasPending
        {
            get { lock (_gate) return _queue.Count > 0; }
        }

        /// <summary>How many events the log has refused permanently since the bus was created.</summary>
        public long RejectedCount
        {
            get { lock (_gate) return _rejectedCount; }
        }

        /// <summary>The most recent refused event (only the latest is kept; earlier ones are in the log output), or null.</summary>
        public RejectedEvent? LastRejected
        {
            get { lock (_gate) return _lastRejected; }
        }

        public void Publish(EventEnvelope envelope)
        {
            if (envelope == null) throw new ArgumentNullException(nameof(envelope));
            var errors = EnvelopeValidator.Validate(envelope);
            if (errors.Count > 0) throw new EnvelopeValidationException(0, errors);
            lock (_gate)
            {
                ThrowIfNotAccepting();
                _queue.Add(envelope);
            }
        }

        public IDisposable Subscribe(string typePrefix, Action<StoredEvent> handler)
        {
            if (typePrefix == null) throw new ArgumentNullException(nameof(typePrefix));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var subscription = new Subscription(this, typePrefix, handler);
            lock (_gate)
            {
                var next = new Subscription[_subscriptions.Length + 1];
                Array.Copy(_subscriptions, next, _subscriptions.Length);
                next[next.Length - 1] = subscription;
                _subscriptions = next;
            }

            return subscription;
        }

        /// <summary>Writes and dispatches up to the per-pump limit; returns how many queued events were taken (stored, duplicate or rejected).</summary>
        public int Pump()
        {
            EnterPump();
            try
            {
                return PumpCore();
            }
            finally
            {
                Volatile.Write(ref _pumping, 0);
            }
        }

        /// <summary>
        /// For shutdown: pumps until nothing is pending (each pump still handles at most the per-pump limit) or
        /// <paramref name="timeoutMs"/> of real time has passed. Returns whether the queue is empty. Errors from the log propagate.
        /// Call <see cref="StopAccepting"/> first.
        /// </summary>
        public bool Drain(int timeoutMs)
        {
            EnterPump();
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (HasPending)
                {
                    PumpCore();
                    if (sw.ElapsedMilliseconds >= timeoutMs) break;
                }

                return !HasPending;
            }
            finally
            {
                Volatile.Write(ref _pumping, 0);
            }
        }

        /// <summary>From now on <see cref="Publish"/> throws; <see cref="Pump"/> and <see cref="Drain"/> still work.</summary>
        public void StopAccepting()
        {
            lock (_gate) _accepting = false;
        }

        private void EnterPump()
        {
            if (Interlocked.CompareExchange(ref _pumping, 1, 0) != 0)
                throw new InvalidOperationException("Pump is already running (it is not re-entrant and must be called from one thread)");
            lock (_gate)
            {
                if (_stopped)
                {
                    Volatile.Write(ref _pumping, 0);
                    throw new InvalidOperationException("the runtime has stopped");
                }
            }
        }

        private int PumpCore()
        {
            EventEnvelope[] batch;
            lock (_gate)
            {
                var take = Math.Min(_queue.Count, _maxEventsPerPump);
                if (take == 0) return 0;
                batch = _queue.GetRange(0, take).ToArray();
            }

            var stored = new List<StoredEvent>(batch.Length);
            int consumed;
            Exception? failure = null;
            try
            {
                consumed = Append(batch, stored, ref failure);
            }
            catch (Exception e)
            {
                // Nothing was written (the log's append is atomic); keep the batch queued for the next pump.
                LogFailure(e, "appending " + batch.Length + " event(s) failed; they stay queued and will be retried");
                throw;
            }

            lock (_gate) _queue.RemoveRange(0, consumed);
            Dispatch(stored);
            if (failure != null)
            {
                LogFailure(failure, "appending failed after " + consumed + " of " + batch.Length + " event(s); the rest stay queued");
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }

            if (_failureKey != null)
            {
                _failureKey = null;
                _logger.Write(LogLevel.Info, Category, "appending works again");
            }

            return consumed;
        }

        // The same kind of failure repeating every pump is logged once; a different one, and recovery, are logged again.
        private void LogFailure(Exception e, string message)
        {
            var key = e.GetType().FullName;
            if (key == _failureKey) return;
            _failureKey = key;
            _logger.Write(LogLevel.Error, Category, message, e);
        }

        /// <summary>After this, <see cref="Publish"/> and <see cref="Pump"/> throw <see cref="InvalidOperationException"/>. Pending events are not written; drain first.</summary>
        public void Stop()
        {
            lock (_gate) _stopped = true;
        }

        private int Append(EventEnvelope[] batch, List<StoredEvent> stored, ref Exception? failure)
        {
            try
            {
                var result = _log.Append(batch);
                CollectStored(batch, result, stored);
                return batch.Length;
            }
            catch (EventIdConflictException)
            {
                return AppendOneByOne(batch, stored, ref failure);
            }
            catch (EnvelopeException)
            {
                return AppendOneByOne(batch, stored, ref failure);
            }
        }

        private int AppendOneByOne(EventEnvelope[] batch, List<StoredEvent> stored, ref Exception? failure)
        {
            for (var i = 0; i < batch.Length; i++)
            {
                try
                {
                    var result = _log.Append(new[] { batch[i] });
                    CollectStored(new[] { batch[i] }, result, stored);
                }
                catch (Exception e) when (e is EventIdConflictException || e is EnvelopeException)
                {
                    lock (_gate)
                    {
                        _rejectedCount++;
                        _lastRejected = new RejectedEvent(batch[i], e);
                    }

                    _logger.Write(LogLevel.Error, Category, "event " + batch[i].Id + " (" + batch[i].Type + ") was refused by the log and is counted in RejectedCount / LastRejected", e);
                }
                catch (Exception e)
                {
                    failure = e;       // transient: this and the following events stay queued
                    return i;
                }
            }

            return batch.Length;
        }

        private static void CollectStored(EventEnvelope[] batch, AppendResult result, List<StoredEvent> stored)
        {
            var appended = 0;
            foreach (var outcome in result.Outcomes) if (outcome == AppendOutcome.Appended) appended++;
            var seq = result.LastSeq - appended + 1;
            for (var i = 0; i < batch.Length; i++)
            {
                if (result.Outcomes[i] != AppendOutcome.Appended) continue;
                stored.Add(new StoredEvent(seq++, batch[i].WithCanonicalPayload()));
            }
        }

        private void Dispatch(List<StoredEvent> events)
        {
            Subscription[] subscriptions;
            lock (_gate) subscriptions = _subscriptions;
            foreach (var stored in events)
            {
                foreach (var subscription in subscriptions)
                {
                    if (!subscription.Active) continue;
                    if (!stored.Envelope.Type.StartsWith(subscription.Prefix, StringComparison.Ordinal)) continue;
                    try
                    {
                        subscription.Handler(stored);
                    }
                    catch (Exception e)
                    {
                        _logger.Write(LogLevel.Error, Category, "a subscriber to '" + subscription.Prefix + "' threw while handling " + stored.Envelope.Type + " (seq " + stored.Seq + ")", e);
                    }
                }
            }
        }

        private void ThrowIfNotAccepting()
        {
            if (_stopped || !_accepting) throw new InvalidOperationException("the runtime has stopped");
        }

        private void Unsubscribe(Subscription subscription)
        {
            lock (_gate)
            {
                var list = new List<Subscription>(_subscriptions);
                list.Remove(subscription);
                _subscriptions = list.ToArray();
            }
        }

        private sealed class Subscription : IDisposable
        {
            private readonly EventBus _bus;
            private volatile bool _active = true;

            public Subscription(EventBus bus, string prefix, Action<StoredEvent> handler)
            {
                _bus = bus;
                Prefix = prefix;
                Handler = handler;
            }

            public string Prefix { get; }

            public Action<StoredEvent> Handler { get; }

            public bool Active => _active;

            public void Dispose()
            {
                _active = false;
                _bus.Unsubscribe(this);
            }
        }
    }
}
