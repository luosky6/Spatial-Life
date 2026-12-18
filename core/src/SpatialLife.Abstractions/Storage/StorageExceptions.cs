using System;
using SpatialLife.Abstractions.Ids;

namespace SpatialLife.Abstractions.Storage
{
    /// <summary>Base class for storage errors.</summary>
    public class StorageException : Exception
    {
        public StorageException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>An appended event reuses an existing ID with different content; the whole batch was rejected.</summary>
    public sealed class EventIdConflictException : StorageException
    {
        public EventIdConflictException(Uuid7 id)
            : base("event id " + id + " already exists with different content")
        {
            Id = id;
        }

        public Uuid7 Id { get; }
    }

    /// <summary>The store file is damaged (bad header, failed integrity check). The file was not modified.</summary>
    public sealed class StorageCorruptedException : StorageException
    {
        public StorageCorruptedException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>The store was written by a newer program. The file was not modified.</summary>
    public sealed class StorageVersionTooNewException : StorageException
    {
        public StorageVersionTooNewException(int fileVersion, int supportedVersion)
            : base("store schema version " + fileVersion + " is newer than the supported version " + supportedVersion)
        {
            FileVersion = fileVersion;
            SupportedVersion = supportedVersion;
        }

        public int FileVersion { get; }

        public int SupportedVersion { get; }
    }

    /// <summary>A schema migration failed; it was rolled back and the version is unchanged.</summary>
    public sealed class StorageMigrationException : StorageException
    {
        public StorageMigrationException(int fromVersion, Exception inner)
            : base("store migration from version " + fromVersion + " failed and was rolled back", inner)
        {
            FromVersion = fromVersion;
        }

        public int FromVersion { get; }
    }

    /// <summary>
    /// The store file could not be read or written for a reason other than damage: missing permission,
    /// I/O error, disk full, read-only file system. The file was not modified.
    /// </summary>
    public sealed class StorageIOException : StorageException
    {
        public StorageIOException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>The store stayed locked by another connection or process beyond the busy timeout.</summary>
    public sealed class StorageBusyException : StorageException
    {
        public StorageBusyException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }
}
