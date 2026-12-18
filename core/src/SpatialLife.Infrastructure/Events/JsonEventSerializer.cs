using System;
using SpatialLife.Abstractions.Events;

namespace SpatialLife.Infrastructure.Events
{
    public sealed class JsonEventSerializer : IEventSerializer
    {
        public string Serialize(EventEnvelope envelope) => throw new NotImplementedException();
        public EventEnvelope Deserialize(string json) => throw new NotImplementedException();
    }
}
