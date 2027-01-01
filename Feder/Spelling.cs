using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

internal static class FederSpelling {
    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFactory {
        void Languages(out IEnumString result);
        void IsSupported([MarshalAs(UnmanagedType.LPWStr)] string lang, out int supported);
        void Create([MarshalAs(UnmanagedType.LPWStr)] string lang, out IChecker result);
    }
    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IChecker {
        void Language(out IntPtr result);
        void Check([MarshalAs(UnmanagedType.LPWStr)] string text, out IntPtr result);
        void Suggest([MarshalAs(UnmanagedType.LPWStr)] string word, out IEnumString result);
    }
    static IChecker? checker;
    internal static string[] Suggest(string word) {
        if (word.Length is < 2 or > 72 || !word.Any(char.IsLetter)) return Array.Empty<string>();
        IEnumString? values=null;
        try {
            if(checker==null) {
                var cls=Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"),true)!;
                var factory=(IFactory)Activator.CreateInstance(cls)!;
                try {
                    foreach(var lang in (FederLocale.Code=="de"?new[]{"de-CH","de-DE"}:new[]{FederLocale.Tag})) {
                        factory.IsSupported(lang,out int supported);
                        if(supported!=0){factory.Create(lang,out checker);break;}
                    }
                } finally {Marshal.ReleaseComObject(factory);}
            }
            if(checker==null)return Array.Empty<string>();
            checker.Suggest(word,out values);
            var next=new string[1];var result=new List<string>();
            while(result.Count<6&&values.Next(1,next,IntPtr.Zero)==0) {
                if(next[0]==word&&result.Count==0)return Array.Empty<string>();
                if(!string.IsNullOrWhiteSpace(next[0])&&next[0]!=word&&!result.Contains(next[0]))result.Add(next[0]);
            }
            return result.ToArray();
        } catch(COMException) { return Array.Empty<string>(); }
        finally { if(values!=null)Marshal.ReleaseComObject(values); }
    }
}
