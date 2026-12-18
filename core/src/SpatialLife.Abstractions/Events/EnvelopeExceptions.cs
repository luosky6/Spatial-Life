using System;
using System.Collections.Generic;

namespace SpatialLife.Abstractions.Events
{
    /// <summary>Base class for envelope errors.</summary>
    public abstract class EnvelopeException : Exception
    {
        protected EnvelopeException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>The JSON text is not a structurally valid envelope.</summary>
    public sealed class EnvelopeFormatException : EnvelopeException
    {
        public EnvelopeFormatException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>
    /// An envelope breaks a schema rule. Thrown by event logs before anything is written; the whole batch is rejected.
    /// </summary>
    public sealed class EnvelopeValidationException : EnvelopeException
    {
        public EnvelopeValidationException(int batchIndex, IReadOnlyList<string> errors)
            : base("envelope #" + batchIndex + " is invalid: " + string.Join("; ", errors))
        {
            BatchIndex = batchIndex;
            Errors = errors;
        }

        /// <summary>Position of the first invalid envelope in the batch.</summary>
        public int BatchIndex { get; }

        /// <summary>Violations reported by <see cref="EnvelopeValidator.Validate"/>.</summary>
        public IReadOnlyList<string> Errors { get; }
    }
}
