(()=>{
 const report=window.coldCloneQA={done:false,error:null,results:[],details:{}};
 const check=(name,pass,detail=null)=>report.results.push({name,pass:!!pass,detail});
 const wait=async(fn,name,ms=20000)=>{const end=performance.now()+ms;do{if(fn())return;await new Promise(r=>setTimeout(r,10))}while(performance.now()<end);throw Error('wait '+name)};
 const gate=()=>{let resolve;const promise=new Promise(r=>resolve=r);return{promise,resolve}};
 const width=i=>320+(i%5)*31,height=i=>420+(i%7)*19,rotation=i=>[0,90,180,270][(i-1)%4],ref=i=>3+(i-1)*2;
 // Exact generated synthetic mixed-size/intrinsic-rotation PDF. No user file.
 function bytes(label){
  const count=600,font=3+count*2,o=['','<< /Type /Catalog /Pages 2 0 R >>',null],kids=[];
  for(let i=1;i<=count;i++){
   const n=ref(i),stream='BT /F1 16 Tf 30 35 Td (EAGER '+label+' PAGE '+i+') Tj ET\n';kids.push(n+' 0 R');
   o[n]='<< /Type /Page /Parent 2 0 R /MediaBox [0 0 '+width(i)+' '+height(i)+'] /Rotate '+rotation(i)+' /Resources << /Font << /F1 '+font+' 0 R >> >> /Contents '+(n+1)+' 0 R >>';
   o[n+1]='<< /Length '+stream.length+' >>\nstream\n'+stream+'endstream';
  }
  o[2]='<< /Type /Pages /Count '+count+' /Kids ['+kids.join(' ')+'] >>';o[font]='<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>';
  let s='%PDF-1.4\n',offsets=['0000000000 65535 f \n'];for(let i=1;i<o.length;i++){offsets.push(String(s.length).padStart(10,'0')+' 00000 n \n');s+=i+' 0 obj\n'+o[i]+'\nendobj\n'}
  const xref=s.length;s+='xref\n0 '+o.length+'\n'+offsets.join('')+'trailer\n<< /Size '+o.length+' /Root 1 0 R >>\nstartxref\n'+xref+'\n%%EOF\n';return new TextEncoder().encode(s)
 }

 (async()=>{
  const app=PDFViewerApplication,active=app.pdfDocument;
  if(!active||active.numPages!==3)throw Error('Dedicated exact anchor fixture required');
  const originalBytes=await active.getData(),auto=localStorage.getItem('federAuto'),delay=localStorage.getItem('saveDelay');
  const setAuto=value=>{if(value===null)localStorage.removeItem('federAuto');else localStorage.setItem('federAuto',value);window.dispatchEvent(new StorageEvent('storage',{key:'federAuto',newValue:value,storageArea:localStorage}))};
  setAuto('off');localStorage.setItem('saveDelay','3600');
  const originalLoad=app.load,hold=gate(),events=[],ac=new AbortController();let doc=null,rawGet=null,reached=false,released=false;
  app.eventBus.on('pagesedited',e=>{if(e.pagesMapper===doc?.pagesMapper)events.push(e.type)},{signal:ac.signal});
  app.load=function(d){
   if(!doc){doc=d;rawGet=d.getPage.bind(d);d.getPage=async n=>{const p=await rawGet(n);if(n===250&&!released){reached=true;await hold.promise}return p}}
   return originalLoad.call(this,d);
  };
  try{
   await app.open({data:bytes('COPY'),filename:'synthetic-cold-copy.pdf'});
   await wait(()=>doc&&app.pdfDocument===doc&&reached,'actual initial worker barrier');
   const v=app.pdfViewer,tm=app.pdfThumbnailViewer,capability=v.pagesPromise;
   const source=v.getPageView(499);
   check('actual source page500 cold during initial worker barrier',v.pagesCount===600&&source?.pdfPage===null&&!v.pageViewsReady);
   if(app.viewsManager.visibleView!==1)document.getElementById('viewsManagerToggleButton').click();
   await wait(()=>app.viewsManager.visibleView===1&&tm.getThumbnail(499)?.checkbox,'actual pages sidebar');
   tm.getThumbnail(499).checkbox.click();const copyButton=document.getElementById('viewsManagerStatusActionCopy');
   if(!copyButton||copyButton.disabled)throw Error('Actual copy command not enabled');
   copyButton.click();await wait(()=>events.includes('copy')&&tm.getThumbnail(0)?.pasteButton,'actual copy mode');
   check('actual sidebar Copy retained a genuinely cold source view',source.pdfPage===null,events);
   tm.getThumbnail(0).pasteButton.click();
   await wait(()=>v.pagesCount===601&&doc.pagesMapper.pagesNumber===601&&events.includes('paste'),'actual cold paste after page1');
   const copied=v.getPageView(1),original=v.getPageView(500);
   check('actual Paste created independent logical view at page2 and preserved original page501',copied!==original&&original===source&&doc.pagesMapper.getPageId(2)===500&&doc.pagesMapper.getPageId(501)===500&&tm.hasStructuralChanges(),{events,views:v.pagesCount});
   released=true;hold.resolve();let settled=false;capability.then(()=>settled=true);await wait(()=>settled&&v.pageViewsReady,'all601 eager geometries after paste');
   const physical=500,ok=p=>p?.pdfPage?.ref?.num===ref(physical)&&p.pdfPage.rotate===rotation(physical)&&p.pdfPage.view[2]===width(physical)&&p.pdfPage.view[3]===height(physical);
   check('copied and original hydrated distinct physical-correct proxies and geometry',ok(copied)&&ok(original)&&copied.pdfPage!==original.pdfPage&&copied.pdfPage.pageNumber===2&&original.pdfPage.pageNumber===501&&v.pageViewsReady);
   const render=async n=>{v.currentPageNumber=n;v.scrollPageIntoView({pageNumber:n});v.update();app.forceRendering();await wait(()=>v.getPageView(n-1).renderingState===3&&v.getPageView(n-1).div.querySelector('.textLayer span')?.textContent?.includes('EAGER COPY PAGE 500'),'actual text render '+n)};
   await render(2);await render(501);
   check('both actual copied and source pages rendered correct physical text',ok(v.getPageView(1))&&ok(v.getPageView(500)));
   const fc=app.findController,bus=app.eventBus,find=()=>bus.dispatch('find',{source:app,type:'again',query:'EAGER COPY PAGE 500',findPrevious:false,caseSensitive:false,entireWord:true,highlightAll:true});
   find();await wait(()=>fc.selected.pageIdx===500&&fc.selected.matchIdx===0&&fc._matchesCountTotal===2&&fc._pendingFindMatches.size===0,'actual search finds both copies');
   find();await wait(()=>fc.selected.pageIdx===1&&fc.selected.matchIdx===0,'actual search wraps to copied slot');
   check('actual search found exactly two logical copies and wrapped correctly',fc.pageMatches[1]?.length===1&&fc.pageMatches[500]?.length===1&&fc._matchesCountTotal===2);
   bus.dispatch('findbarclose',{source:app});
   // Serialize actual structural output through worker, independently reopen
   // bytes; never save through native host or alter the synthetic fixture.
   const mapping=doc.pagesMapper.getPageMappingForSaving(),saved=await doc.extractPages(mapping.pageInfos,mapping.copyLevels);
   const{getDocument}=await import(new URL('../build/pdf.mjs',location.href));
   const task=getDocument({data:saved,disableFontFace:true,standardFontDataUrl:new URL('standard_fonts/',location.href).href,cMapUrl:new URL('cmaps/',location.href).href,cMapPacked:true});
   try{const reopened=await task.promise,p2=await reopened.getPage(2),p501=await reopened.getPage(501),text=async p=>(await p.getTextContent()).items.map(x=>x.str).join(' ');
    check('actual worker serialized/reopened both copies with exact text, rotation and size',reopened.numPages===601&&await text(p2)==='EAGER COPY PAGE 500'&&await text(p501)==='EAGER COPY PAGE 500'&&p2.rotate===rotation(500)&&p501.rotate===rotation(500)&&p2.view[2]===width(500)&&p501.view[2]===width(500)&&p2.view[3]===height(500)&&p501.view[3]===height(500));
   }finally{await task.destroy()}
  }finally{
   released=true;hold.resolve();if(doc&&rawGet)doc.getPage=rawGet;app.load=originalLoad;ac.abort();
   await app.open({data:originalBytes.slice(),filename:'anchor-fixture-3.pdf'});await app.pdfViewer.firstPagePromise;
   await wait(()=>app.pdfDocument?.numPages===3&&!federDirty(false),'restore original clean synthetic fixture');
   if(delay===null)localStorage.removeItem('saveDelay');else localStorage.setItem('saveDelay',delay);setAuto(auto);
  }
  check('original synthetic fixture restored and zero runtime errors',app.pdfDocument.numPages===3&&!federDirty(false)&&window.errors.length===0,{errors:window.errors.slice(0,5)});
 })().catch(e=>report.error=String(e.stack||e)).finally(()=>report.done=true);
 return true;
})()
