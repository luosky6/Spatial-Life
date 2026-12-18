using System;
using System.Collections.Generic;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Storage
{
    public sealed class SqliteStorageFactory : IStorageFactory
    {
        public const int BaseSchemaVersion = 1;
        public SqliteStorageFactory(SqliteStorageOptions options, IIdGenerator ids, IClock clock, IReadOnlyList<IStorageMigration>? migrations = null) { }
        public int SupportedSchemaVersion => throw new NotImplementedException();
        public IStorage Open() => throw new NotImplementedException();
    }
}
