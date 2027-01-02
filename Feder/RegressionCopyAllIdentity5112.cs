#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestCopyAllIdentity5112(){
  var t=active!;int pass=0;
  bool observe=File.ReadAllText("step32").Trim()=="copyallobserve5112";
  if(Path.GetFileName(t.FilePath)!="copy-all-old-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic copy-all-old-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS COPYALL "+label);pass++;return;}await Task.Delay(60);}while(Environment.TickCount64<end);
   throw new Exception("FAIL COPYALL "+label+" "+await t.Run("JSON.stringify({first:window.caFirst,text:window.caText,done:window.caDone,held:window.caHeld,error:window.caError,errors:window.errors})"));
  }
  await t.Run("window.caV=PDFViewerApplication.pdfViewer;window.caOld=caV.pdfDocument;window.caFirst=null;void caV.getAllText().then(s=>window.caFirst=s)");
  await Need("typeof caFirst==='string'&&caFirst.replace(/\\s+/g,' ').trim()==='OLD ONE OLD TWO'","real original two-page PDF extraction exact");
  // Hold a real page's already-obtained text content after the worker read.
  // The replacement destroys old PDF.js state, but the deferred result is
  // intentionally still available to expose an incorrect next-page lookup.
  await t.Run("window.caHeld=false;window.caSetup=false;window.caDone=false;window.caText=undefined;window.caError=null;void(async()=>{const p=await caOld.getPage(1),items=await p.getTextContent();const gate=new Promise(r=>window.caRelease=r);p.getTextContent=()=>{caHeld=true;return gate.then(()=>items)};caSetup=true;void caV.getAllText().then(s=>{caText=s;caDone=true},e=>{caError=String(e);caDone=true})})()");
  await Need("caSetup&&caHeld&&!caDone&&caV.pdfDocument===caOld","real old page-one text extraction held before continuation");
  var bytes=Convert.ToBase64String(File.ReadAllBytes(Path.GetFullPath("copy-all-new-5112.pdf")));
  await t.Run("void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0)),filename:'copy-all-new-5112.pdf'})");
  await Need("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==caOld&&caV.pdfDocument===PDFViewerApplication.pdfDocument&&caV.pagesCount===2","same WebView actually opens distinct two-page PDF while old extraction held",25000);
  await t.Run("caRelease()");
  if(observe){
   await Need("caDone&&!caError&&typeof caText==='string'&&caText.replace(/\\s+/g,' ').trim()==='OLD ONE NEW TWO'","released extraction mixes real old first page and real replacement second page");
   Log("COPYALL BASELINE TOTAL "+pass+" pass; defect reproduced");return;
  }
  await Need("caDone&&!caError&&caText===null","replacement invalidates entire old extraction instead of mixing or copying partial text");
  await t.Run("window.caNewText=null;void caV.getAllText().then(s=>caNewText=s)");
  await Need("typeof caNewText==='string'&&caNewText.replace(/\\s+/g,' ').trim()==='NEW ONE NEW TWO'","replacement document can extract complete correct text");
  // Cancellation arriving during the final page's worker await must also
  // suppress the already collected prefix and final page.
  await t.Run("window.caHeld=false;window.caDone=false;window.caText=undefined;window.caError=null;window.caAbort=new AbortController();void(async()=>{const p=await caV.pdfDocument.getPage(2),items=await p.getTextContent(),original=p.getTextContent.bind(p),gate=new Promise(r=>window.caRelease=r);p.getTextContent=()=>{caHeld=true;return gate.then(()=>items)};void caV.getAllText(caAbort.signal).then(s=>{caText=s;caDone=true},e=>{caError=String(e);caDone=true}).finally(()=>{p.getTextContent=original})})()");
  await Need("caHeld&&!caDone&&!caAbort.signal.aborted","real final-page text extraction held");
  await t.Run("caAbort.abort();caRelease()");
  await Need("caDone&&!caError&&caText===null","late cancellation during final page returns null, never partial document");
  await t.Run("window.caAgain=null;void caV.getAllText().then(s=>caAgain=s)");
  await Need("typeof caAgain==='string'&&caAgain.replace(/\\s+/g,' ').trim()==='NEW ONE NEW TWO'","normal extraction after cancellation still exact");
  await Need("window.errors.length===0","no runtime errors");
  // Deliberately use the production extraction method, never touch the
  // system clipboard. Callback delivery race is covered by source test.
  Log("COPYALL TOTAL "+pass+" pass 0 fail");
 }
}
#endif
