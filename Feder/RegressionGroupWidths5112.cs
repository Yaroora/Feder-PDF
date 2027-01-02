#if TEST
partial class Desk{
 async Task TestGroupWidths5112(){
  if(active!.FilePath!=null||tabs.Count!=1)throw new Exception("Use a fresh isolated blank session");
  int pass=0;
  void Check(bool ok,string label){Log((ok?"PASS":"FAIL")+" GROUP WIDTH "+label);if(!ok)throw new Exception(label);pass++;}
  int U(int n)=>(int)Math.Round(n*strip.DeviceDpi/96.0);
  int Expected(TabGroup g)=>Math.Clamp(TextRenderer.MeasureText(g.Name,strip.Font).Width+U(30),U(62),U(174));
  bool Width(TabGroup g)=>strip.TestGroupBox(g).Width==Expected(g);
  var first=active!;
  var group=new TabGroup{Name="Math",ColorIndex=4};Assign(first,group);
  var second=Add(null);var other=new TabGroup{Name="Wirtschaft",ColorIndex=7};Assign(second,other);
  SelectTab(first);
  Check(Width(group)&&Width(other),"initial native widths equal uncached GDI");
  group.Name="I";Check(Width(group),"short rename respects minimum");
  group.Name="A deliberately very very long subject name for the maximum";
  Check(Width(group)&&strip.TestGroupBox(group).Width==U(174),"long rename respects maximum");
  group.Name="Économie / Physik";Check(Width(group),"unicode rename matches GDI");
  group.Name="Math";Check(Width(group),"return to cached label remains exact");
  var original=strip.Font;
  using(var bigger=new Font(original.FontFamily,original.Size+4,original.Style)){
   try{
    strip.Font=bigger;
    Check(Width(group)&&Width(other),"font change uses new native widths");
   }finally{strip.Font=original;}
  }
  Check(Width(group)&&Width(other),"restored font uses original widths");
  strip.Theme(true);Check(Width(group)&&Width(other),"light theme preserves group geometry");
  strip.Theme(false);Check(Width(group)&&Width(other),"dark theme preserves group geometry");
  strip.Toggle(group);await Task.Delay(240);Check(group.Collapsed&&Width(group),"collapse animation preserves header width");
  strip.Toggle(group);await Task.Delay(240);Check(!group.Collapsed&&Width(group),"expand animation preserves header width");
  strip.TestMove(other,group);await Task.Delay(240);
  Check(tabs.IndexOf(second)<tabs.IndexOf(first)&&Width(group)&&Width(other),"dragged group reordered with exact widths");
  Check(first.Group==group&&second.Group==other,"group identities preserved");
  Drop(second);
  Log("GROUP WIDTH TOTAL "+pass+" pass 0 fail");
 }
}
#endif
