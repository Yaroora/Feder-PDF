using System.Text;
using System.Text.Json;

// Shared by all same-user Feder processes, even separate Windows sessions.
// Keep only one immutable byte snapshot. Routine identical writes do not
// reopen the file, serialize to disk, or force a disk flush on the UI thread.
internal sealed class SessionFile(string path){
    byte[]? expected;
    bool observed,durablyWritten;
#if TEST
    internal Action? BeforeReplace;
    internal int Writes,Reads;
    internal long WrittenBytes;
#endif
    byte[]? ReadCurrent(){
        try{
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            var bytes=new byte[checked((int)input.Length)];input.ReadExactly(bytes);
#if TEST
            Reads++;
#endif
            return bytes;
        }catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    static bool Same(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.AsSpan().SequenceEqual(b);
    internal byte[]? ReadInitial(){
        expected=ReadCurrent();observed=true;durablyWritten=false;
        return expected;
    }
    internal static T? Decode<T>(byte[] bytes){
        // File.ReadAllText previously detected UTF BOMs. Preserve compatibility
        // with older manually repaired or migrated session snapshots.
        using var reader=new StreamReader(new MemoryStream(bytes,false),Encoding.UTF8,true);
        return JsonSerializer.Deserialize<T>(reader.ReadToEnd());
    }
    internal void BackupDamaged(byte[] snapshot){
        // Preserve the exact bytes we attempted to parse, not a later version
        // of the pathname which another Windows session may have replaced.
        using var backup=new FileStream(path+".damaged-"+Guid.NewGuid().ToString("N")+".bak",FileMode.CreateNew,FileAccess.Write,FileShare.None);
        backup.Write(snapshot);backup.Flush(true);
    }
    internal bool Write(byte[] snapshot,bool durable=false){
        if(!observed)return false;
        // This bypass never changes disk. Explicit close still checks the
        // shared pathname, even if the serialized state is unchanged.
        if(!durable&&Same(snapshot,expected))return true;
        string? temp=null;
        try{
            using var gate=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            var actual=ReadCurrent();
            if(!Same(actual,expected))return false; // other writer owns newer state
            if(durable&&durablyWritten&&Same(actual,snapshot))return true;
            temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                output.Write(snapshot);
                // Debounced routine saves avoid synchronous physical disk
                // flushing. The final app close flushes its exact snapshot.
                output.Flush(durable);
            }
#if TEST
            BeforeReplace?.Invoke();
#endif
            // Existing readers with delete sharing retain their old exact
            // snapshot under Windows ReplaceFile. First creation may never
            // overwrite a path that appeared since the observed-null check.
            if(actual!=null)File.Replace(temp,path,null);
            else File.Move(temp,path);
            expected=snapshot;durablyWritten=durable;
#if TEST
            Writes++;WrittenBytes+=snapshot.Length;
#endif
            return true;
        }catch{return false;}
        finally{if(temp!=null){try{File.Delete(temp);}catch{}}}
    }
}
