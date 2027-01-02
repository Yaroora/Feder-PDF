#if TEST
using System.Text;
partial class Desk {
 async Task TestSession5112(){
  int pass=0;
  void Need(bool ok,string label){if(!ok)throw new Exception("FAIL SESSION "+label);Log("PASS SESSION "+label);pass++;}
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use a fresh isolated blank TEST session");
  string dir=Path.Combine(Environment.CurrentDirectory,"session-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  string target=Path.Combine(dir,"tabs.json");
  byte[] A=Encoding.UTF8.GetBytes("{\"sample\":1}"),B=Encoding.UTF8.GetBytes("{\"sample\":2}"),C=Encoding.UTF8.GetBytes("{\"sample\":3}");
  bool At(byte[] expected)=>File.ReadAllBytes(target).SequenceEqual(expected);
  bool NoTemps()=>!Directory.EnumerateFiles(dir,"*.tmp").Any();
  var first=new SessionFile(target);
  Need(!first.Write(A)&&first.ReadInitial()==null&&!File.Exists(target),"no write before observed snapshot");
  Need(first.Write(A)&&At(A)&&first.Writes==1&&first.WrittenBytes==A.Length,"actual atomic first routine write");
  int reads=first.Reads;
  Need(Enumerable.Range(0,50).All(_=>first.Write(A))&&first.Writes==1&&first.WrittenBytes==A.Length&&first.Reads==reads&&At(A),"50 identical routine writes coalesced with zero per-attempt reads or writes");
  Log("SESSION NOOP FIXTURE attempts=50 avoided_write_bytes="+(50L*A.Length)+" avoided_writes=50");
  var rival=new SessionFile(target);
  using(var reader=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
   bool observed=rival.ReadInitial()!.SequenceEqual(A),wrote=first.Write(B);var held=new byte[A.Length];reader.ReadExactly(held);
   Need(observed&&wrote&&held.SequenceEqual(A)&&At(B),"two observed writers, held reader keeps exact old snapshot while first advances shared file");
  }
  Need(rival.Write(A)&&!rival.Write(C)&&!rival.Write(A,true)&&At(B)&&NoTemps(),"stale routine no-op never overwrites; changed or durable stale writer fails closed");
  using(var gate=new FileStream(target+".lock",FileMode.Open,FileAccess.ReadWrite,FileShare.None))
      Need(!first.Write(C)&&At(B)&&NoTemps(),"held cross-session gate prevents concurrent mutation");
  first.BeforeReplace=()=>throw new IOException("synthetic interruption before session publish");
  Need(!first.Write(C)&&At(B)&&NoTemps(),"interrupted staging preserves exact old state and cleans only owned temp");
  first.BeforeReplace=null;
  Need(first.Write(C)&&At(C)&&NoTemps(),"next valid routine write recovers normally");
  int beforeDurable=first.Writes;
  Need(first.Write(C,true)&&first.Writes==beforeDurable+1&&At(C),"explicit durable close flushes unchanged routine snapshot");
  Need(first.Write(C,true)&&first.Writes==beforeDurable+1&&At(C),"already durable exact close avoids second write after comparing");
  var x=new SessionFile(target);var y=new SessionFile(target);x.ReadInitial();y.ReadInitial();
  var attempts=await Task.WhenAll(Task.Run(()=>x.Write(A)),Task.Run(()=>y.Write(B)));
  Need(attempts.Count(ok=>ok)==1&&At(attempts[0]?A:B)&&NoTemps(),"actual concurrent independent session writers cannot both replace same observed state");
  string damagedPath=Path.Combine(dir,"damaged.json");
  byte[] bad=[0xff,0x00,0x7b];File.WriteAllBytes(damagedPath,bad);
  var damaged=new SessionFile(damagedPath);var original=damaged.ReadInitial()!;
  File.WriteAllBytes(damagedPath,C);damaged.BackupDamaged(original);
  Need(Directory.GetFiles(dir,"damaged.json.damaged-*.bak").Single() is string backup&&File.ReadAllBytes(backup).SequenceEqual(bad)&&!damaged.Write(B,true)&&File.ReadAllBytes(damagedPath).SequenceEqual(C),"damaged recovery preserves exact parsed older bytes without overwriting newer state");
  var legacy=Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("{\"sample\":4}")).ToArray();
  Need(SessionFile.Decode<Dictionary<string,int>>(legacy)?["sample"]==4,"legacy Unicode BOM detection retained");
  // Exercise the real Desk session writer with lazy PDF tabs and shared group
  // identity, including a selected grouped document and collapsed group.
  string a=Path.Combine(dir,"first.pdf"),b=Path.Combine(dir,"second.pdf");MakeResourceFixture(a,0);MakeResourceFixture(b,0);
  var one=Add(a,useSpare:false);var two=Add(b,useSpare:false);
  var group=new TabGroup{Name="Session QA group",ColorIndex=10};
  one.Group=two.Group=group;SelectTab(two);two=active!;await Ready(two);
  timer.Stop();group.Collapsed=true;
  string posA="{\"page\":1,\"zoom\":\"page-fit\"}",posB="{\"page\":1,\"stamp\":\""+Guid.NewGuid().ToString("N")+"\"}";
  one.Position=posA;two.Position=posB;
  int prior=sessionFile.Writes;
  Need(Persist()&&sessionFile.Writes==prior+1,"real Desk writes changed grouped snapshot once");
  byte[] snapshot=File.ReadAllBytes(session);var state=SessionFile.Decode<State>(snapshot)!;
  Need(state.Tabs.Count==2&&state.Active==1&&state.PaletteVersion==1&&state.Tabs[0].File==a&&state.Tabs[1].File==b&&state.Tabs[0].View==posA&&state.Tabs[1].View==posB&&state.Tabs.All(s=>s.Group?.Id==group.Id&&s.Group.Name==group.Name&&s.Group.ColorIndex==10&&s.Group.Collapsed),"actual native persisted data keeps ordered tabs, shared group properties, selected tab and exact view positions");
  prior=sessionFile.Writes;reads=sessionFile.Reads;long bytes=sessionFile.WrittenBytes;
  Need(Enumerable.Range(0,50).All(_=>Persist())&&sessionFile.Writes==prior&&sessionFile.Reads==reads&&sessionFile.WrittenBytes==bytes&&File.ReadAllBytes(session).SequenceEqual(snapshot),"real Desk identical routine snapshots produce zero additional file reads/writes");
  Log("SESSION DESK NOOP attempts=50 avoided_write_bytes="+(50L*snapshot.Length)+" avoided_writes=50 snapshot_bytes="+snapshot.Length);
  Need(Persist(true)&&sessionFile.Writes==prior+1&&File.ReadAllBytes(session).SequenceEqual(snapshot),"real Desk final durable save preserves exact snapshot");
  Log("SESSION TOTAL "+pass+" pass 0 fail");
 }
}
#endif
