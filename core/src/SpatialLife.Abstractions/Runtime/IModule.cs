using SpatialLife.Abstractions.Config;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Abstractions.Runtime
{
    /// <summary>
    /// A runtime module (an engine) switched on by <c>runtime.modules</c>. The hand-written composition
    /// root (S02-Q8) constructs enabled modules, restores and replays their stateful components, then calls
    /// <see cref="Start"/> in a fixed order and <see cref="Stop"/> in reverse order. Both are called on the
    /// thread that runs the pump.
    /// </summary>
    public interface IModule
    {
        /// <summary>Module name; equals its key under <c>runtime.modules</c>, e.g. <c>spatial</c>.</summary>
        string Name { get; }

        /// <summary>
        /// Called once, after the module's stateful components have been restored and replayed and before
        /// the first pump. Throwing fails startup: modules already started are stopped in reverse order and
        /// the store is closed (spec §7).
        /// </summary>
        void Start(IModuleContext context);

        /// <summary>
        /// Called once during shutdown, only for modules whose <see cref="Start"/> returned, after pending
        /// events are drained and background tasks cancelled, and after the final snapshot. Should not throw; an exception is logged and
        /// the remaining modules are still stopped.
        /// </summary>
        void Stop();
    }

    /// <summary>
    /// What the runtime gives a module. The same instance is created before the module is constructed
    /// (the composition root passes it to the constructor) and is later passed to
    /// <see cref="IModule.Start"/>; it stays valid until <see cref="IModule.Stop"/> returns.
    /// </summary>
    public interface IModuleContext
    {
        /// <summary>
        /// This module's configuration section (e.g. <c>spatial</c>). Holds no secret values: provider
        /// sections contain only <c>secret://</c> references.
        /// </summary>
        IConfigSection Config { get; }

        IEventBus Bus { get; }

        IScheduler Scheduler { get; }

        IClock Clock { get; }

        /// <summary>Already seeded from the store's <c>MaxHlc</c> before any module is constructed.</summary>
        IHybridLogicalClock Hlc { get; }

        IIdGenerator Ids { get; }

        /// <summary>Log sink; redaction of resolved secret values is applied by the runtime.</summary>
        ILog Log { get; }

        /// <summary>
        /// Register a component whose state is snapshotted and restored. Allowed only in the construction
        /// phase, before the first <see cref="IModule.Start"/> call; afterwards throws
        /// <see cref="System.InvalidOperationException"/>. A second component with the same
        /// <see cref="IStatefulComponent.ComponentId"/> throws <see cref="System.ArgumentException"/>.
        /// </summary>
        void RegisterStateful(IStatefulComponent component);
    }
}
