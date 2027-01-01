using System.Globalization;
using System.Reflection;
using System.Text.Json;
internal static class FederLocale {
    static readonly string[] Codes={"de","en","fr","it","es"};
    static readonly string[] Tags={"de-DE","en-US","fr-FR","it-IT","es-ES"};
    static string location="";
    static int column=0;
    static Dictionary<string,string[]> entries=new(StringComparer.Ordinal);
    internal static string Code=>Codes[column];
    internal static string Tag=>Tags[column];
    internal static string Choice {get;private set;}="de";
    internal static bool IsValid(string value)=>Array.IndexOf(Codes,value)>=0;
    internal static void Initialize(string folder){
        location=Path.Combine(folder,"language.txt");
        try {
            string value=File.Exists(location)?File.ReadAllText(location).Trim():"de";
            if(IsValid(value)){column=Array.IndexOf(Codes,value);Choice=value;}
        }catch{}
        try {
            using var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("feder-locales.json");
            if(s!=null){var list=JsonSerializer.Deserialize<string[][]>(s)??Array.Empty<string[]>();foreach(var row in list)if(row.Length==Codes.Length)entries[row[0]]=row;}
            var culture=CultureInfo.GetCultureInfo(Code=="de"?"de-CH":Tag);
            CultureInfo.CurrentCulture=culture;CultureInfo.CurrentUICulture=culture;
            CultureInfo.DefaultThreadCurrentCulture=culture;CultureInfo.DefaultThreadCurrentUICulture=culture;
        }catch{}
    }
    internal static string T(string key)=>entries.TryGetValue(key,out var row)?row[column]:key;
    internal static bool SaveChoice(string code){
        if(!IsValid(code)||string.IsNullOrEmpty(location))return false;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(location)!);
            var temp=location+".tmp";
            File.WriteAllText(temp,code);
            File.Move(temp,location,true);
            Choice=code;return true;
        }catch{return false;}
    }
}
