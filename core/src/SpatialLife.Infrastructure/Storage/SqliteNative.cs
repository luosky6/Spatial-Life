using System;
using SpatialLife.Abstractions.Storage;
using SQLitePCL;

namespace SpatialLife.Infrastructure.Storage
{
    /// <summary>
    /// Thin wrapper over SQLitePCLRaw's low-level API. SQLitePCLRaw keeps its provider in process-wide state;
    /// setting it once here is the only global state in the store.
    /// </summary>
    internal static class SqliteNative
    {
        private static readonly object InitGate = new object();
        private static bool _initialized;

        public static void EnsureInitialized()
        {
            lock (InitGate)
            {
                if (_initialized) return;
                raw.SetProvider(new SQLite3Provider_e_sqlite3());
                _initialized = true;
            }
        }

        /// <summary>Map a failed result code to a typed storage exception.</summary>
        public static StorageException Error(int rc, string what, sqlite3? db)
        {
            string detail = db != null ? raw.sqlite3_errmsg(db).utf8_to_string() ?? "" : "";
            string message = what + " failed (" + rc + "): " + detail;
            switch (rc & 0xFF)
            {
                case raw.SQLITE_BUSY:
                case raw.SQLITE_LOCKED:
                    return new StorageBusyException(message);
                case raw.SQLITE_CORRUPT:
                case raw.SQLITE_NOTADB:
                    return new StorageCorruptedException(message);
                case raw.SQLITE_IOERR:
                case raw.SQLITE_CANTOPEN:
                case raw.SQLITE_PERM:
                case raw.SQLITE_READONLY:
                case raw.SQLITE_FULL:
                case raw.SQLITE_AUTH:
                    return new StorageIOException(message);
                default:
                    return new StorageException(message);
            }
        }
    }

    /// <summary>One connection. Not thread-safe; the owner serializes access.</summary>
    internal sealed class SqliteDb : IDisposable
    {
        private SqliteDb(sqlite3 handle)
        {
            Handle = handle;
        }

        public sqlite3 Handle { get; }

        public static SqliteDb Open(string path, bool readOnly, int busyTimeoutMs)
        {
            int flags = readOnly ? raw.SQLITE_OPEN_READONLY : raw.SQLITE_OPEN_READWRITE | raw.SQLITE_OPEN_CREATE;
            return OpenWith(path, flags, busyTimeoutMs);
        }

        /// <summary>
        /// Read-only open with <c>immutable=1</c>: SQLite creates no <c>-wal</c> / <c>-shm</c> and takes no locks.
        /// Only valid while no <c>-wal</c> exists next to the file.
        /// </summary>
        public static SqliteDb OpenImmutable(string path, int busyTimeoutMs) =>
            OpenWith(FileUri(path) + "?mode=ro&immutable=1", raw.SQLITE_OPEN_READONLY | raw.SQLITE_OPEN_URI, busyTimeoutMs);

        /// <summary>
        /// <c>file:</c> URI for an absolute path, percent-encoding everything but unreserved characters,
        /// '/' and ':' (Windows drive letters), so spaces, '#' and '?' in paths are safe.
        /// </summary>
        internal static string FileUri(string path)
        {
            string full = System.IO.Path.GetFullPath(path).Replace('\\', '/');
            if (!full.StartsWith("/", StringComparison.Ordinal)) full = "/" + full; // C:/x -> /C:/x
            var sb = new System.Text.StringBuilder("file://");
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(full))
            {
                char c = (char)b;
                bool plain = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == '-' || c == '.' || c == '_' || c == '~' || c == '/' || c == ':';
                if (plain) sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static SqliteDb OpenWith(string filename, int flags, int busyTimeoutMs)
        {
            SqliteNative.EnsureInitialized();
            string path = filename;
            int rc = raw.sqlite3_open_v2(filename, out var handle, flags, null);
            if (rc != raw.SQLITE_OK)
            {
                var error = SqliteNative.Error(rc, "open " + path, handle);
                handle.Dispose();
                throw error;
            }
            raw.sqlite3_extended_result_codes(handle, 1);
            raw.sqlite3_busy_timeout(handle, busyTimeoutMs);
            return new SqliteDb(handle);
        }

        public void Exec(string sql)
        {
            int rc = raw.sqlite3_exec(Handle, sql);
            if (rc != raw.SQLITE_OK) throw SqliteNative.Error(rc, Describe(sql), Handle);
        }

        public SqliteStatement Prepare(string sql)
        {
            int rc = raw.sqlite3_prepare_v2(Handle, sql, out var stmt);
            if (rc != raw.SQLITE_OK)
            {
                stmt.Dispose();
                throw SqliteNative.Error(rc, Describe(sql), Handle);
            }
            return new SqliteStatement(this, stmt, sql);
        }

        /// <summary>First column of the first row as text, or null when there is no row.</summary>
        public string? ScalarText(string sql)
        {
            using (var s = Prepare(sql))
            {
                return s.Step() ? s.Text(0) : null;
            }
        }

        public long ScalarLong(string sql)
        {
            using (var s = Prepare(sql))
            {
                return s.Step() ? s.Long(0) : 0;
            }
        }

        public long LastInsertRowId => raw.sqlite3_last_insert_rowid(Handle);

        public void Dispose() => raw.sqlite3_close_v2(Handle);

        private static string Describe(string sql)
        {
            var one = sql.Replace('\n', ' ').Trim();
            return one.Length > 60 ? one.Substring(0, 60) + "…" : one;
        }
    }

    internal sealed class SqliteStatement : IDisposable
    {
        private readonly SqliteDb _db;
        private readonly sqlite3_stmt _stmt;
        private readonly string _sql;

        public SqliteStatement(SqliteDb db, sqlite3_stmt stmt, string sql)
        {
            _db = db;
            _stmt = stmt;
            _sql = sql;
        }

        public SqliteStatement Reset()
        {
            raw.sqlite3_reset(_stmt);
            raw.sqlite3_clear_bindings(_stmt);
            return this;
        }

        public SqliteStatement Bind(int index, long value)
        {
            Check(raw.sqlite3_bind_int64(_stmt, index, value));
            return this;
        }

        public SqliteStatement Bind(int index, long? value) => value.HasValue ? Bind(index, value.Value) : BindNull(index);

        public SqliteStatement Bind(int index, string? value)
        {
            if (value == null) return BindNull(index);
            Check(raw.sqlite3_bind_text(_stmt, index, value));
            return this;
        }

        public SqliteStatement Bind(int index, byte[] value)
        {
            Check(raw.sqlite3_bind_blob(_stmt, index, value));
            return this;
        }

        public SqliteStatement BindNull(int index)
        {
            Check(raw.sqlite3_bind_null(_stmt, index));
            return this;
        }

        /// <summary>True when a row is available; false when done.</summary>
        public bool Step()
        {
            int rc = raw.sqlite3_step(_stmt);
            if (rc == raw.SQLITE_ROW) return true;
            if (rc == raw.SQLITE_DONE) return false;
            var error = SqliteNative.Error(rc, "step", _db.Handle);
            raw.sqlite3_reset(_stmt);
            throw error;
        }

        public void Run()
        {
            while (Step())
            {
            }
        }

        public bool IsNull(int col) => raw.sqlite3_column_type(_stmt, col) == raw.SQLITE_NULL;

        public long Long(int col) => raw.sqlite3_column_int64(_stmt, col);

        public long? NullableLong(int col) => IsNull(col) ? (long?)null : Long(col);

        public string? Text(int col) => IsNull(col) ? null : raw.sqlite3_column_text(_stmt, col).utf8_to_string();

        public string RequiredText(int col) => Text(col) ?? throw new StorageCorruptedException("unexpected NULL in column " + col);

        public byte[] Blob(int col) => IsNull(col) ? Array.Empty<byte>() : raw.sqlite3_column_blob(_stmt, col).ToArray();

        public void Dispose() => _stmt.Dispose();

        private void Check(int rc)
        {
            if (rc != raw.SQLITE_OK) throw SqliteNative.Error(rc, "bind for " + _sql, _db.Handle);
        }
    }
}
