using System.Text;
using System.Text.RegularExpressions;

internal static class UpdateNotificationPreference {
    const string FileName="skipped-update.txt";
    static bool StableTag(string? tag)=>tag!=null&&Regex.IsMatch(tag,@"\Av\d{1,5}\.\d{1,5}\.\d{1,5}\z",RegexOptions.CultureInvariant)&&Version.TryParse(tag[1..],out _);
    static bool TryRead(string profile,out string? stored){
        stored=null;
        try{
            string path=Path.Combine(profile,FileName);
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(input.Length>64)return true;
            using var reader=new StreamReader(input,Encoding.UTF8,true);
            stored=reader.ReadToEnd().Trim();return true;
        }catch(FileNotFoundException){return true;}
        catch(DirectoryNotFoundException){return true;}
        catch{return false;}
    }
    internal static bool IsSkipped(string profile,string tag)=>
        StableTag(tag)&&TryRead(profile,out var stored)&&string.Equals(stored,tag,StringComparison.Ordinal);
    internal static bool Suppress(string profile,string tag,bool manual,string? offeredTag)=>
        !manual&&(string.Equals(offeredTag,tag,StringComparison.Ordinal)||IsSkipped(profile,tag));
    internal static bool Set(string profile,string tag,bool skipped){
        if(!StableTag(tag))return false;
        if(!skipped){
            // An unreadable preference is not proof the exact skip is absent.
            // Surface the failure instead of falsely confirming an uncheck.
            if(!TryRead(profile,out var stored))return false;
            if(!string.Equals(stored,tag,StringComparison.Ordinal))return true;
        }
        string? temporary=null;
        try{
            Directory.CreateDirectory(profile);
            string path=Path.Combine(profile,FileName);temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var bytes=Encoding.UTF8.GetBytes(skipped?tag:"");
                output.Write(bytes);output.Flush(true);
            }
            // Existing Windows readers with delete sharing retain their old
            // complete snapshot. First creation must not overwrite a racer.
            if(File.Exists(path))File.Replace(temporary,path,null);
            else File.Move(temporary,path);
            return true;
        }catch{return false;}
        finally{if(temporary!=null)try{File.Delete(temporary);}catch{}}
    }
}
