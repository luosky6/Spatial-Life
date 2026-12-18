using System;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Ids
{
    public sealed class Uuid7Generator : IIdGenerator
    {
        public Uuid7Generator(IClock clock) { }
        public Uuid7 NewId() => throw new NotImplementedException();
    }
}
