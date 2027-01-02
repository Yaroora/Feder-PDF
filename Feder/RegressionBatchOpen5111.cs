#if TEST
partial class Desk {
 async Task TestBatchOpen5111(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use a fresh isolated blank TEST session");
  int pass=0;
  void Check(bool condition,string label){Log((condition?"PASS":"FAIL")+" BATCH OPEN "+label);if(!condition)throw new Exception(label);pass++;}
  var first=active!;
  var paths=Enumerable.Range(1,5).Select(i=>Path.GetFullPath($"batch-open-{i}.pdf")).ToArray();
  foreach(var p in paths)MakeResourceFixture(p,0);
  OpenBatch(paths.Take(3));
  Check(tabs.Count==3&&tabs.Select(t=>t.FilePath).SequenceEqual(paths.Take(3)),"ordered multi-open, blank reused exactly once");
  Check(ReferenceEquals(tabs[0],first)&&active!.FilePath==paths[2],"reused existing blank and selected final document");
  Check(tabs[0].Started&&!tabs[1].Started&&tabs[2].Started,"intermediate renderer remains lazy");
  await Ready(active!);
  Check(await active!.Run("PDFViewerApplication.pdfDocument.numPages")=="1","final PDF opened");
  var last=active;
  OpenBatch(new[]{paths[2],paths[2]});
  Check(tabs.Count==3&&active==last&&!tabs[1].Started,"duplicate batch selects existing tab without starting another");
  var group=new TabGroup{Name="Batch target",ColorIndex=5};
  var middle=tabs.Single(t=>t.FilePath==paths[1]);Assign(middle,group);
  SelectTab(first);await Ready(first);
  var gbox=strip.TestGroupBox(group);
  var position=new Point(gbox.Left+gbox.Width/2,gbox.Top+gbox.Height/2);
  var missing=Path.GetFullPath("batch-open-missing.pdf");
  if(File.Exists(missing))throw new Exception("Missing PDF fixture unexpectedly exists");
  strip.TestFilesDrop(new[]{missing},position);
  Check(active==first&&first.Group==null&&tabs.Count==3&&middle.Group==group,"invalid group drop does not move unrelated active tab");
  long until=Environment.TickCount64+2000;
  while(await first.Run("Boolean(!document.getElementById('notice').hidden&&document.getElementById('notice').textContent.includes('batch-open-missing.pdf'))")!="true"&&Environment.TickCount64<until)await Task.Delay(30);
  Check(await first.Run("Boolean(!document.getElementById('notice').hidden&&document.getElementById('notice').textContent.includes('batch-open-missing.pdf'))")=="true","invalid PDF reported via inline notice");
  Check(!ModalOpen&&active==first,"invalid drop leaves editor nonmodal and active");
  gbox=strip.TestGroupBox(group);position=new Point(gbox.Left+gbox.Width/2,gbox.Top+gbox.Height/2);
  strip.TestFilesDrop(new[]{paths[3],paths[1],paths[2],paths[1]},position);
  Check(tabs.Count==4&&tabs.Select(t=>t.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count()==4,"mixed existing and new drop keeps unique tabs");
  Check(active!.FilePath==paths[1]&&active.Group==group,"last valid target becomes active in intended group");
  Check(tabs.Single(t=>t.FilePath==paths[3]).Group==group&&tabs.Single(t=>t.FilePath==paths[2]).Group==group&&first.Group==null,"actual dropped documents assigned, unrelated tab untouched");
  Check(!tabs.Single(t=>t.FilePath==paths[3]).Started,"new intermediate group document is lazy");
  Check(tabs.Where(t=>t.Group==group).Count()==3&&tabs.FindLastIndex(t=>t.Group==group)-tabs.FindIndex(t=>t.Group==group)==2,"group remains contiguous");
  await Ready(active!);
  Check(await active!.Run("PDFViewerApplication.pdfDocument.numPages")=="1","selected grouped document opens");
  var selected=active;
  checking=true;
  try{OpenBatch(new[]{paths[4]},source:active);}finally{checking=false;}
  Check(active==selected&&tabs.Count==4,"close checking rejects delayed batch without mutation");
  modal=new ModalRequest{Tab=active!};
  try{OpenBatch(new[]{paths[4]},source:active);}finally{modal=null;}
  Check(active==selected&&tabs.Count==4,"modal confirmation rejects delayed batch without mutation");
  exiting=true;
  try{OpenBatch(new[]{paths[4]});}finally{exiting=false;}
  Check(active==selected&&tabs.Count==4,"exit rejects delayed batch without resurrecting tabs");
  var stale=new FederWindow(this,null);stale.Dispose();
  OpenBatch(new[]{paths[4]},source:stale);
  Check(active==selected&&tabs.Count==4,"disposed source cannot queue documents");
  OpenBatch(new[]{paths[4]},source:first);
  Check(active==selected&&tabs.Count==5,"hidden source batch does not steal newer active tab");
  var queued=tabs.Single(t=>t.FilePath==paths[4]);
  Check(!queued.Started&&queued.Group==null,"hidden source new document stays lazy and standalone");
  OpenBatch(new[]{paths[0]});
  Check(active==first&&first.Group==null&&tabs.Count==5,"existing standalone document remains standalone");
  Log("BATCH OPEN TOTAL "+pass+" pass 0 fail");
 }
}
#endif
