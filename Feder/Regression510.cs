#if TEST
partial class Desk {
 async Task TestTabs510(){
  if(tabs.Any(t=>t.FilePath!=null))throw new Exception("Blank fixture only");
  var initial=active!;
  Width=1600;
  var chem=new TabGroup{Name="Chemie",ColorIndex=10};
  var ict=new TabGroup{Name="ICT",ColorIndex=14,Collapsed=true};
  var sp=new TabGroup{Name="Schwerpunkt",ColorIndex=1,Collapsed=true};
  var de=new TabGroup{Name="Deutsch",ColorIndex=11,Collapsed=true};
  initial.Group=chem;
  var second=Add(null);second.Group=chem;
  var i=Add(null);i.Group=ict;
  var g=Add(null);g.Group=sp;
  var d=Add(null);d.Group=de;
  strip.Reveal();
  int passed=0;
  void Need(bool condition,string label){
   if(!condition)throw new Exception("FAIL "+label);
   Log("PASS "+label);passed++;
  }
  FederWindow New(){AddBlank();return active!;}
  Point At(Rectangle r,bool after)=>new(after?r.Right-3:r.Left+3,r.Height/2);
  Point Middle(Rectangle r)=>new(r.Left+r.Width/2,r.Height/2);
  void Drag(FederWindow src,Point p,TabGroup? expect,string label){
   var preview=strip.TestDragPreview(src,p);
   Need(preview.HasValue&&preview.Value.Group==expect,label+" preview target");
   var tint=expect?.Tint()??ColorTranslator.FromHtml("#99E3C9");
   Need(preview!.Value.Color.ToArgb()==tint.ToArgb(),label+" preview color");
   using(var b=new Bitmap(strip.Width,strip.Height)){
    strip.DrawToBitmap(b,strip.ClientRectangle);
    var x=Math.Clamp(preview.Value.X,1,b.Width-2);var y=b.Height/2;
    Need(Enumerable.Range(Math.Max(0,x-3),Math.Min(7,b.Width-Math.Max(0,x-3))).Any(px=>b.GetPixel(px,y).ToArgb()==tint.ToArgb()),label+" painted pixel");
    b.Save("tabs510-"+passed+".png");
   }
   strip.TestDrop(p);
   Need(src.Group==expect,label+" committed group");
   Need(tabs.Count(t=>t==src)==1,label+" no duplicated tab");
   Need(ict.Collapsed,label+" ICT stays closed");
  }
  var n=New();
  Drag(n,At(strip.TestTabBox(second),true),chem,"open Chemie after document");
  Need(tabs.IndexOf(n)==tabs.IndexOf(second)+1,"exact Chemie tab order");
  var q=New();
  Drag(q,Middle(strip.TestGroupBox(chem)),chem,"open Chemie chip");
  Need(tabs.IndexOf(q)+1==tabs.IndexOf(initial),"first tab after Chemie chip");
  var s=New();
  Drag(s,At(strip.TestGroupBox(de),false),null,"between closed Schwerpunkt and Deutsch");
  Need(tabs.IndexOf(s)==tabs.IndexOf(g)+1&&tabs.IndexOf(s)+1==tabs.IndexOf(d),"standalone exact gap");
  Need(sp.Collapsed&&de.Collapsed,"closed neighbors remain closed");
  var a=New();
  Drag(a,At(strip.TestGroupBox(ict),false),null,"before collapsed ICT");
  Need(tabs.IndexOf(a)+1==tabs.IndexOf(i),"before whole ICT block");
  de.Collapsed=false;strip.Reveal();
  var bnew=New();
  Drag(bnew,At(strip.TestGroupBox(de),false),de,"open Deutsch chip blue");
  Need(tabs.IndexOf(bnew)+1==tabs.IndexOf(d),"Deutsch first child");
  sp.Collapsed=false;strip.Reveal();
  var c=New();
  Drag(c,At(strip.TestGroupBox(sp),true),sp,"open Schwerpunkt gray");
  Need(tabs.IndexOf(c)+1==tabs.IndexOf(g),"Schwerpunkt first child");
  SelectTab(q);strip.Reveal();
  Drag(q,At(strip.TestGroupBox(ict),true),null,"remove tab from open subject next to closed ICT");
  Need(tabs.IndexOf(q)==tabs.IndexOf(i)+1,"after ICT block");
  Need(tabs.Where(x=>x.Group==chem).Count()==3,"Chemie retains all other tabs");
  var original=tabs.ToArray();
  var preview=strip.TestDragPreview(q,new Point(20,strip.Height+20));
  Need(preview==null,"outside strip no preview");strip.TestDrop(new Point(20,strip.Height+20));
  Need(original.SequenceEqual(tabs),"outside strip no reorder");
  Need(tabs.GroupBy(t=>t.Group).Where(x=>x.Key!=null).All(x=>tabs.FindLastIndex(t=>t.Group==x.Key)-tabs.FindIndex(t=>t.Group==x.Key)+1==x.Count()),"all groups contiguous");
  Log("PASS tabs510 complete "+passed+" assertions");
  await Task.Delay(80);
 }
}
#endif
