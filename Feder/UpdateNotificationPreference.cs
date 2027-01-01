using System.Text;
using System.Text.RegularExpressions;

internal static class UpdateNotificationPreference {
    const string FileName="skipped-update.txt";
    static bool StableTag(string? tag)=>tag!=null&&Regex.IsMatch(tag,@"\Av\d{1,5}\.\d{1,5}\.\d{1,5}\z",RegexOptions.CultureInvariant)&&Version.TryParse(tag[1..],out _);
    internal static bool IsSkipped(string profile,string tag){
        if(!StableTag(tag))return false;
        try{
            string path=Path.Combine(profile,FileName);
            using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(input.Length>64)return false;
            using var reader=new StreamReader(input,Encoding.UTF8,true);
            return string.Equals(reader.ReadToEnd().Trim(),tag,StringComparison.Ordinal);
        }catch{return false;}
    }
    internal static bool Suppress(string profile,string tag,bool manual,string? offeredTag)=>
        !manual&&(string.Equals(offeredTag,tag,StringComparison.Ordinal)||IsSkipped(profile,tag));
    internal static bool Set(string profile,string tag,bool skipped){
        if(!StableTag(tag))return false;
        if(!skipped&&!IsSkipped(profile,tag))return true;
        string? temporary=null;
        try{
            Directory.CreateDirectory(profile);
            string path=Path.Combine(profile,FileName);temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var bytes=Encoding.UTF8.GetBytes(skipped?tag:"");
                output.Write(bytes);output.Flush(true);
            }
            File.Move(temporary,path,true);return true;
        }catch{return false;}
        finally{if(temporary!=null)try{File.Delete(temporary);}catch{}}
    }
}
