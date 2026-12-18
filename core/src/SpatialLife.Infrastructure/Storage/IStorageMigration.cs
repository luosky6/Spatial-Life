namespace SpatialLife.Infrastructure.Storage
{
    /// <summary>
    /// One store schema step, from <see cref="FromVersion"/> to <c>FromVersion + 1</c>. Runs inside the
    /// opening transaction; throwing rolls everything back. Published migrations are never edited: fix
    /// problems with a new version (AGENTS.md §1.3).
    /// </summary>
    public interface IStorageMigration
    {
        int FromVersion { get; }

        void Apply(IStorageMigrationContext context);
    }

    /// <summary>What a migration may do to the database.</summary>
    public interface IStorageMigrationContext
    {
        /// <summary>Execute one or more SQL statements without results.</summary>
        void Execute(string sql);
    }
}
