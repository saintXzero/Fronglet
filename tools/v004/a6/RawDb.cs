using System.Runtime.InteropServices;

// Independent raw-payload reader avoids silently discarding unknown fields. Writer is used
// ONLY on files generated inside the disposable fixture, never owner saves or supplied paths.
static class RawDb
{
    const string Lib="winsqlite3.dll";
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Row(IntPtr s,int n,IntPtr fields,IntPtr names);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string p,out IntPtr d,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_exec(IntPtr d,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,Row? cb,IntPtr arg,out IntPtr error);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr d);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void sqlite3_free(IntPtr error);
    static string? Exec(string path,string sql,bool writer)
    {
        var rc=sqlite3_open_v2(path,out var db,writer?2:1,IntPtr.Zero);
        try{
            if(rc!=0)throw new IOException("fixture SQLite open");
            string? found=null;int rows=0;
            Row cb=(_,count,vals,_)=>{rows++;if(count>0)found=Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(vals));return 0;};
            int result=sqlite3_exec(db,sql,cb,IntPtr.Zero,out var error);
            if(error!=IntPtr.Zero)sqlite3_free(error);
            GC.KeepAlive(cb);
            if(result!=0||(!writer&&rows!=1))throw new IOException("fixture SQLite row count/statement");
            return found;
        }finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
    }
    public static string Read(string path)=>Exec(path,"SELECT payload FROM world_save WHERE slot='world'",false)??throw new InvalidDataException();
    public static void Replace(string path,string json)=>Exec(path,"UPDATE world_save SET payload='"+json.Replace("'","''")+"' WHERE slot='world'",true);
}
