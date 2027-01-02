#if TEST
using System.Text;
partial class Desk{
 void TestSkipPreference5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string profile=Path.GetFullPath("synthetic-skip-pref-5112"),path=Path.Combine(profile,"skipped-update.txt"),absent=Path.Combine(profile,"never-created");
  if(Directory.Exists(profile)||File.Exists(profile))throw new Exception("Fresh isolated synthetic profile only");
  const string a="v5.11.1",b="v5.11.2";
  int pass=0;
  void Need(bool ok,string label){if(!ok)throw new Exception("FAIL SKIP PREF "+label);Log("PASS SKIP PREF "+label);pass++;}
  string Held(Stream s){using var reader=new StreamReader(s,Encoding.UTF8,true,1024,leaveOpen:true);return reader.ReadToEnd();}
  Need(UpdateNotificationPreference.Set(absent,a,false)&&!Directory.Exists(absent),"absent exact skip is a successful no-op with no extra directory");
  Need(UpdateNotificationPreference.Set(profile,a,true)&&File.ReadAllText(path)==a&&UpdateNotificationPreference.IsSkipped(profile,a),"first native skip creates exact stable tag");
  using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){
   Need(!UpdateNotificationPreference.Set(profile,a,false),"exclusive unreadable skip cannot falsely report unchecked");
  }
  Need(File.ReadAllText(path)==a&&UpdateNotificationPreference.IsSkipped(profile,a),"failed uncheck preserves exact prior preference");
  using(var reader=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
   bool replaced=UpdateNotificationPreference.Set(profile,b,true);
   Need(replaced&&Held(reader)==a&&File.ReadAllText(path)==b&&UpdateNotificationPreference.IsSkipped(profile,b),"actual Windows held reader sees old snapshot, new exact tag atomically replaced");
  }
  Need(UpdateNotificationPreference.Set(profile,a,false)&&File.ReadAllText(path)==b&&UpdateNotificationPreference.IsSkipped(profile,b),"unchecking other exact version never erases current skipped release");
  using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   Need(!UpdateNotificationPreference.Set(profile,a,true)&&Held(locked)==b,"locked non-delete-sharing target reports write failure, old tag intact");
  }
  Need(File.ReadAllText(path)==b&&!Directory.GetFiles(profile,"*.tmp").Any(),"failed replace leaves no temp and preserves persisted tag");
  using(var reader=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
   bool cleared=UpdateNotificationPreference.Set(profile,b,false);
   Need(cleared&&Held(reader)==b&&File.ReadAllText(path)==""&&!UpdateNotificationPreference.IsSkipped(profile,b),"actual native uncheck atomically clears exact tag despite reader");
  }
  byte[] malformed=Enumerable.Repeat((byte)'x',65).ToArray();File.WriteAllBytes(path,malformed);
  Need(!UpdateNotificationPreference.IsSkipped(profile,a)&&UpdateNotificationPreference.Set(profile,a,false)&&File.ReadAllBytes(path).SequenceEqual(malformed),"malformed preference is not a falsely matched exact tag and unrelated bytes retained");
  Need(!UpdateNotificationPreference.Set(profile,"v5.11.3-beta",true)&&File.ReadAllBytes(path).SequenceEqual(malformed),"nonstable version rejected without preference mutation");
  Need(UpdateNotificationPreference.Set(profile,a,true)&&UpdateNotificationPreference.Suppress(profile,a,false,null)&&!UpdateNotificationPreference.Suppress(profile,b,false,null)&&!UpdateNotificationPreference.Suppress(profile,a,true,a),"exact tag suppression and manual check behavior unchanged after recovery");
  Log("SKIP PREF TOTAL "+pass+" pass 0 fail");
 }
}
#endif
