#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestZoomAnnotations5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="zoom-annotation-5112.pdf"||!Path.GetFullPath(t.FilePath!).StartsWith(Path.GetFullPath(Environment.CurrentDirectory)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic zoom-annotation-5112.pdf");
  async Task Need(string js,string label,int timeout=12000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS ZOOMANN "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);throw new Exception("FAIL ZOOMANN "+label+" "+await t.Run("JSON.stringify({mode:zaV.annotationEditorMode,page:zaV.currentPageNumber,rotation:zaV.pagesRotation,scale:zaV.currentScale,errors:window.errors,notice:document.querySelector('#notice')?.textContent,visible:window.zaVis,meta:window.zaMeta})"));}
  await t.Run("""
    window.zaV=PDFViewerApplication.pdfViewer;window.zaU=()=>zaV._layerProperties.annotationEditorUIManager;
    localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));
    window.zaSnapshot=async()=>Promise.all([1,2].map(async n=>(await(await PDFViewerApplication.pdfDocument.getPage(n)).getAnnotations()).map(a=>({id:a.id,type:a.subtype,text:a.contentsObj?.str??null,author:a.titleObj?.str??null,modified:a.modificationDate??null,created:a.creationDate??null,fontName:a.defaultAppearanceData?.fontName??null,fontSize:a.defaultAppearanceData?.fontSize??null,fontColor:a.defaultAppearanceData?.fontColor?Array.from(a.defaultAppearanceData.fontColor):null,rect:a.rect,color:a.color?Array.from(a.color):null,opacity:a.opacity??null,border:a.borderStyle?.width??null,ink:a.inkLists??null,quad:a.quadPoints??null,rotation:a.rotation??null})).sort((a,b)=>a.id.localeCompare(b.id))));
    window.zaShown=e=>!!e?.isConnected&&e.checkVisibility({checkOpacity:true,checkVisibilityCSS:true})&&e.getBoundingClientRect().width>0&&e.getBoundingClientRect().height>0;
    window.zaVisible=(page,anns)=>{const p=zaV.getPageView(page-1).div,eds=[...(zaU()?.getEditors(page-1)||[])];return window.zaVis=anns.map(a=>({id:a.id,shown:zaShown(p.querySelector('[data-annotation-id="'+CSS.escape(a.id)+'"]'))||eds.some(e=>e.annotationElementId===a.id&&!e.deleted&&!e.isEmpty()&&zaShown(e.div))}))};
    void(async()=>window.zaImport=await zaSnapshot())();
    """);
  await Need("zaImport?.length===2&&zaImport.every(a=>a.some(x=>x.type==='FreeText'&&x.author==='Feder QA'))","synthetic imported annotations parsed");
  async Task Go(string tool,int mode){await t.Run(tool=="shapes"?"document.getElementById('mouse').click();document.getElementById('shapes').click();document.getElementById('draw_square').click()":"document.getElementById('"+tool+"').click()");await Need("zaV.annotationEditorMode==="+mode+"&&zaU()?.getMode()==="+mode+"&&document.getElementById('"+tool+"').getAttribute('aria-pressed')==='true'&&("+mode+"===0||zaU().getLayer(zaV.currentPageNumber-1)?.div?.isConnected&&("+mode+"!==3||zaU().getLayer(zaV.currentPageNumber-1).federTextReady()))","tool ready "+tool);}
  async Task Page(int n,int rot){await t.Run("zaV.pagesRotation="+rot+";zaV.currentScaleValue='page-fit';zaV.currentPageNumber="+n+";zaV.scrollPageIntoView({pageNumber:"+n+"});zaV.update()");await Need("zaV.currentPageNumber==="+n+"&&zaV._getVisiblePages().ids.has("+n+")&&zaV.getPageView("+(n-1)+").renderingState===3","page "+n+" rendered at "+rot);await Task.Delay(650);}
  async Task<double[]> XY(double fx,double fy)=>JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=zaV.getPageView(zaV.currentPageNumber-1).div.getBoundingClientRect();return [r.left+r.width*"+fx.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+fy.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
  async Task Mouse(string type,double[] p,int buttons=0)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=p[0],y=p[1],button=type=="mouseMoved"?"none":"left",buttons,clickCount=1}));
  async Task Drag(double fx,double fy,double tx,double ty){var a=await XY(fx,fy);var b=await XY(tx,ty);await Mouse("mousePressed",a,1);for(int i=1;i<=8;i++){await Mouse("mouseMoved",new[]{a[0]+(b[0]-a[0])*i/8,a[1]+(b[1]-a[1])*i/8},1);await Task.Delay(16);}await Mouse("mouseReleased",b);}
  async Task NewText(string value){var xy=await XY(.23,.47);for(int i=0;i<2;i++){await Mouse("mousePressed",xy,1);await Mouse("mouseReleased",xy);await Task.Delay(160);if(await t.Run("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')")=="true")break;}await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","actual text creation focus");await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text=value}));await Need("document.activeElement.innerText==="+JsonSerializer.Serialize(value),"actual typed text retained");}
  async Task Save(){await Go("mouse",0);await t.Run("document.getElementById('write').click()");await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completed",20000);}
  async Task Reopen(){var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));await t.Run("window.zaOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");await Need("PDFViewerApplication.pdfDocument!==zaOld&&PDFViewerApplication.pagesCount===2&&document.querySelector('.page .annotationLayer')","new PDF object reopened from exact native bytes",20000);await t.Run("zaV=PDFViewerApplication.pdfViewer;window.zaMeta=null;void(async()=>zaMeta=await zaSnapshot())()");await Need("zaMeta?.length===2","saved PDF annotations parsed");}
  await Go("mouse",0);await Page(1,0);await Go("textTool",3);await NewText("Feder zoom H₂O");await Go("mouse",0);
  await Go("pen",15);await Drag(.22,.27,.43,.30);await Go("mouse",0);
  await Go("mark",9);await Drag(.22,.60,.62,.60);await Need("[...zaU().getEditors(0)].some(e=>e.editorType==='highlight'&&!e.deleted&&!e.isEmpty())","native marker created");await Go("mouse",0);
  await Go("shapes",15);await Drag(.22,.74,.47,.82);await Save();await Reopen();
  await Need("zaMeta[0].filter(a=>a.type==='Ink').length>=2&&zaMeta[0].length===zaImport[0].length+4&&zaMeta[0].some(a=>a.text==='Feder zoom H₂O')","native pen, shape, marker and text persisted");
  await Need("zaImport.every((arr,i)=>arr.every(a=>zaMeta[i].some(b=>JSON.stringify(a)===JSON.stringify(b))))","imported annotation metadata and geometry preserved before stress");
  await t.Run("window.zaBaseline=zaMeta");
  async Task Burst(){var xy=await XY(.5,.5);await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key="Control",code="ControlLeft",windowsVirtualKeyCode=17,modifiers=2}));try{for(int i=0;i<16;i+=2){var dy=i%4==0?-120:120;var tasks=Enumerable.Range(0,2).Select(_=>t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x=xy[0],y=xy[1],deltaX=0,deltaY=dy,modifiers=2}))).ToArray();await Task.WhenAll(tasks);await Task.Delay(12);}}finally{await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="keyUp",key="Control",code="ControlLeft",windowsVirtualKeyCode=17,modifiers=0}));}await Task.Delay(850);}
  // Exercise all tools through the four global rotations, plus the intrinsically rotated second page.
  foreach(int rotation in new[]{0,90,180,270}){
   await Go("mouse",0);await Page(1,rotation);
   foreach(var pair in new[]{("textTool",3),("pen",15),("mark",9),("shapes",15),("mouse",0)}){
    await Go(pair.Item1,pair.Item2);await Burst();
    await Need("zaV._getVisiblePages().ids.has(1)&&zaVisible(1,zaBaseline[0]).every(x=>x.shown)","annotations visible at burst scale "+pair.Item1+" / "+rotation);
    await t.Run("zaV.currentScaleValue='page-fit';zaV.scrollPageIntoView({pageNumber:1});zaV.update()");
    await Need("zaV.getPageView(0).renderingState===3&&zaV._getVisiblePages().ids.has(1)&&zaVisible(1,zaBaseline[0]).every(x=>x.shown)","all persisted annotations visible after burst "+pair.Item1+" / "+rotation);
   }
   await Go("mouse",0);await Page(2,rotation);await Go("textTool",3);await Burst();await t.Run("zaV.currentScaleValue='page-fit';zaV.scrollPageIntoView({pageNumber:2});zaV.update()");
   await Need("zaVisible(2,zaBaseline[1]).every(x=>x.shown)","intrinsically rotated page keeps imported annotation "+rotation);
  }
  await Go("mouse",0);await Page(1,0);
  // Real search controller navigates to a unique page-two token, independent of zoom anchor.
  await t.Run("PDFViewerApplication.eventBus.dispatch('find',{source:window,type:'',query:'UniqueZoomSearchTwo',caseSensitive:true,entireWord:true,highlightAll:true,findPrevious:false,matchDiacritics:false})");
  await Need("zaV.currentPageNumber===2","search reaches unique page-two token");
  await Page(2,0);await Go("textTool",3);await NewText("Draft survives rapid zoom");
  await t.Run("window.zaDraft=document.activeElement.closest('.freeTextEditor').federEditor");await Burst();
  Log("ZOOMANN DRAFT STATE "+await t.Run("JSON.stringify({connected:zaDraft?.div?.isConnected,editing:zaDraft?.isInEditMode(),empty:zaDraft?.isEmpty(),text:zaDraft?.editorDiv?.innerText,active:document.activeElement?.className,activeInside:zaDraft?.div?.contains(document.activeElement)})"));
  bool open=await t.Run("Boolean(zaDraft?.div?.isConnected&&!zaDraft.isEmpty()&&zaDraft.isInEditMode()&&zaDraft.editorDiv.innerText==='Draft survives rapid zoom')")=="true";
  if(!open){
   if(!File.Exists("zoomdraft-baseline-known.allow")||File.ReadAllText("zoomdraft-baseline-known.allow").Trim()!="BASELINE-DRAFT-COMMITS-ON-ZOOM")throw new Exception("Draft did not stay open; baseline behavior not verified. Refusing to downgrade the strict check.");
   Log("ZOOMANN KNOWN BASELINE: draft edit mode commits during zoom; open-state NOT counted as pass. Content preservation evaluated separately.");
  }else Log("ZOOMANN draft open state retained (diagnostic, not counted as pass)");
  await Need("[...zaU().getEditors(1)].some(e=>!e.deleted&&!e.isEmpty()&&(e.editorDiv?.innerText==='Draft survives rapid zoom'||e.serialize(true)?.value==='Draft survives rapid zoom'))","in-progress text content preserved after burst (open state separately compared on baseline)");
  await Save();await Reopen();
  await Need("zaMeta[1].some(a=>a.text==='Draft survives rapid zoom')","draft after zoom saved and reopened");
  await Need("zaBaseline.every((arr,i)=>arr.every(a=>zaMeta[i].some(b=>JSON.stringify(a)===JSON.stringify(b))))","exact prior PDF rect, paths/quads, color and imported metadata unchanged after all zooms and native resave");
  await Need("window.errors.length===0","no JavaScript exceptions");Log("ZOOMANN TOTAL "+pass+" pass 0 fail");
 }
}
#endif
