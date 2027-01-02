(()=>{
 const report=window.viewOwnerQA={done:false,error:null,results:[],details:{}};
 const check=(name,pass,detail=null)=>report.results.push({name,pass:!!pass,detail});
 const wait=async(fn,name,ms=15000)=>{const end=performance.now()+ms;do{if(fn())return;await new Promise(r=>setTimeout(r,10))}while(performance.now()<end);throw Error('wait '+name)};
 const gate=()=>{let resolve;const promise=new Promise(r=>resolve=r);return{promise,resolve}};
 (async()=>{
  const app=PDFViewerApplication,active=app.pdfDocument;
  if(!active||active.numPages!==3)throw Error('Exact synthetic anchor fixture required');
  const originalBytes=await active.getData(),{PDFDocument,StandardFonts}=PDFLib;
  async function bytes(label,count){
   const p=await PDFDocument.create(),font=await p.embedFont(StandardFonts.Helvetica);
   for(let i=0;i<count;i++){const page=p.addPage([400+i*30,560+i*12]);page.drawText(label+' synthetic page '+i,{x:30,y:500,font,size:18})}
   return p.save({useObjectStreams:false});
  }
  const oldBytes=await bytes('OLD DELAYED',3),newBytes=await bytes('NEW CURRENT',2);
  if(oldBytes.length===newBytes.length)throw Error('Distinct synthetic lengths required');
  const dl=gate(),layout=gate();let oldDoc=null,newDoc=null,oldDownload=null,oldLayoutReady=false;
  const events=[],views=[],ac=new AbortController(),originalLoad=app.load,originalView=app.setInitialView;
  for(const n of ['documentloaded','documentinit'])app.eventBus.on(n,()=>events.push({type:n,doc:app.pdfDocument===newDoc?'new':app.pdfDocument===oldDoc?'old':'other'}),{signal:ac.signal});
  app.setInitialView=function(...args){views.push({doc:this.pdfDocument===newDoc?'new':this.pdfDocument===oldDoc?'old':'other',hash:args[0]??null});return originalView.apply(this,args)};
  app.load=function(doc){
   if(!oldDoc){oldDoc=doc;
    const download=doc.getDownloadInfo.bind(doc),getLayout=doc.getPageLayout.bind(doc);
    doc.getDownloadInfo=()=>download().then(info=>{oldDownload=info;return dl.promise});
    doc.getPageLayout=()=>getLayout().then(value=>{oldLayoutReady=true;return layout.promise.then(()=>value)});
   }else if(!newDoc)newDoc=doc;
   return originalLoad.call(this,doc);
  };
  try{
   await app.open({data:oldBytes.slice(),filename:'synthetic-view-owner-old.pdf'});
   await wait(()=>oldDoc&&app.pdfDocument===oldDoc&&oldDownload&&oldLayoutReady,'actual old document worker metadata held');
   await app.pdfViewer.firstPagePromise;
   // Complete old page geometry independently of its held initial-view metadata.
   // This gives the stale baseline both actual initial-view opportunities, not
   // a later timeout after the fixture has already been restored.
   app.pdfViewer.currentScaleValue='page-fit';app.pdfViewer.update();app.forceRendering();
   let oldPagesReady=false;app.pdfViewer.pagesPromise.then(()=>oldPagesReady=true);
   await wait(()=>oldPagesReady,'old native pages geometry ready');
   check('old native document ready, metadata intentionally held',oldDoc.numPages===3&&!events.some(e=>e.doc==='old'&&e.type==='documentinit')&&oldDownload.length===oldBytes.length,{oldLength:oldDownload.length});
   await app.open({data:newBytes.slice(),filename:'synthetic-view-owner-new.pdf'});
   await wait(()=>newDoc&&app.pdfDocument===newDoc&&events.some(e=>e.doc==='new'&&e.type==='documentinit')&&events.some(e=>e.doc==='new'&&e.type==='documentloaded'),'new current document initialized');
   const v=app.pdfViewer;await v.pagesPromise;v.currentScaleValue='1.5';v.currentPageNumber=2;v.scrollPageIntoView({pageNumber:2});v.update();
   // Snapshot only after the legitimate new initial page sequence has settled.
   await new Promise(r=>setTimeout(r,100));
   const snap=()=>({length:app._contentLength,page:v.currentPageNumber,scale:v.currentScale,rotation:v.pagesRotation});
   const before=snap(),e0=events.length,v0=views.length;
   check('new native document initialized at chosen page and scale',newDoc.numPages===2&&before.length===newBytes.length&&before.page===2&&Math.abs(before.scale-1.5)<.001,before);
   dl.resolve(oldDownload);layout.resolve();
   await Promise.all([dl.promise,layout.promise]);for(let i=0;i<12;i++)await Promise.resolve();
   await new Promise(r=>setTimeout(r,150));
   const after=snap(),lateEvents=events.slice(e0),lateViews=views.slice(v0);
   report.details={before,after,lateEvents,lateViews,oldLength:oldBytes.length,newLength:newBytes.length};
   check('obsolete download cannot overwrite current byte length or dispatch documentloaded',after.length===before.length&&!lateEvents.some(e=>e.type==='documentloaded'),{before:before.length,after:after.length,lateEvents});
   check('obsolete initial view cannot reset current viewer or dispatch documentinit',lateViews.length===0&&!lateEvents.some(e=>e.type==='documentinit')&&before.page===after.page&&before.scale===after.scale&&before.rotation===after.rotation,{before,after,lateViews,lateEvents});
   check('current document identity and clean state preserved',app.pdfDocument===newDoc&&!federDirty(false));
  }finally{
   // Release all gates even on failure, restore exact original synthetic bytes
   // through the actual app loading path. No save or disk document is mutated.
   dl.resolve(oldDownload??{length:oldBytes.length});layout.resolve();
   app.load=originalLoad;app.setInitialView=originalView;ac.abort();
   await app.open({data:originalBytes.slice(),filename:'anchor-fixture-3.pdf'});
   await app.pdfViewer.firstPagePromise;
   await wait(()=>app.pdfDocument?.numPages===3,'original synthetic fixture restored');
  }
  check('synthetic host fixture restored with no runtime errors',app.pdfDocument.numPages===3&&window.errors.length===0,{errors:window.errors});
 })().catch(e=>report.error=String(e.stack||e)).finally(()=>report.done=true);
 return true;
})()
