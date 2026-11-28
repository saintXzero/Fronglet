using System.Runtime.InteropServices;
using System.Text.Json;
using Fronglet.Simulation;

namespace Fronglet.Persistence;

/// <summary>Small Windows x64 adapter for the SQLite library bundled with Windows.</summary>
public static class SqliteWorldStore
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int RowCallback(IntPtr state, int count, IntPtr values, IntPtr names);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, RowCallback? callback, IntPtr state, out IntPtr error);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void sqlite3_free(IntPtr pointer);
    private static void Execute(IntPtr db, string sql, RowCallback? callback = null)
    {
        int code = sqlite3_exec(db, sql, callback, IntPtr.Zero, out var error);
        if (code == 0) return;
        string message = Marshal.PtrToStringUTF8(error) ?? "SQLite error " + code;
        if (error != IntPtr.Zero) sqlite3_free(error);
        throw new IOException(message);
    }
    public static void Save(string path, WorldSave snapshot)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        if (sqlite3_open_v2(path, out var db, 6, IntPtr.Zero) != 0) { if (db != IntPtr.Zero) sqlite3_close(db); throw new IOException("Cannot open world database."); }
        try
        {
            Execute(db, "PRAGMA busy_timeout=3000; PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;");
            Execute(db, "CREATE TABLE IF NOT EXISTS world_save(slot TEXT PRIMARY KEY, version INTEGER NOT NULL, saved_utc TEXT NOT NULL, payload TEXT NOT NULL);");
            string payload = JsonSerializer.Serialize(snapshot).Replace("'", "''");
            Execute(db, "BEGIN IMMEDIATE;");
            try
            {
                Execute(db, $"INSERT OR REPLACE INTO world_save(slot,version,saved_utc,payload) VALUES('world',{snapshot.Version},'{DateTime.UtcNow:O}','{payload}'); COMMIT;");
            }
            catch { Execute(db, "ROLLBACK;"); throw; }
        }
        finally { sqlite3_close(db); }
    }
    public static WorldSave Load(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("No world has been saved yet.", path);
        if (sqlite3_open_v2(path, out var db, 1, IntPtr.Zero) != 0) { if (db != IntPtr.Zero) sqlite3_close(db); throw new IOException("Cannot read world database."); }
        try
        {
            string? payload = null;
            RowCallback row = (_, count, values, _) => { if (count > 0) payload = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(values)); return 0; };
            Execute(db, "PRAGMA busy_timeout=3000;");
            Execute(db, "SELECT payload FROM world_save WHERE slot='world' AND version IN (1,2,3);", row);
            GC.KeepAlive(row);
            return payload == null ? throw new InvalidDataException("No compatible world save found.") : JsonSerializer.Deserialize<WorldSave>(payload) ?? throw new InvalidDataException("Invalid save payload.");
        }
        finally { sqlite3_close(db); }
    }
}
